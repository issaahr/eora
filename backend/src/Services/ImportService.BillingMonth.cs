using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Entities.Ingestion;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Rules;
using HouseholdExpenseManager.Api.Services.Interfaces;

namespace HouseholdExpenseManager.Api.Services;

internal sealed partial class ImportService
{
    /// <inheritdoc />
    public async Task ReviewHistoryMonthAsync(int id, ReviewCardMonthRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await store.InTransactionAsync(async () =>
            {
                var entry = await store.FindTransactionAsync(id, cancellationToken)
                    ?? throw new NotFoundException("Lançamento não encontrado.");
                await EnsureCardExpenseAsync(entry, cancellationToken);
                EnsureReviewVersion(entry, request);
                RecordBillingMonth(entry, request.Month, entry.BillingForecastMonth);
                await store.MarkProvisionalItemsReviewedAsync(entry.Id, cancellationToken);
                await store.SaveAsync(cancellationToken);
            }, cancellationToken);
        }
        catch (ImportWriteException exception) when (exception.IsConcurrencyConflict)
        {
            throw new ConflictException("O lançamento mudou. Confira o mês atualizado.");
        }
    }

    /// <inheritdoc />
    public Task<ImportBatchDetail> ReviewImportMonthAsync(Guid batchId, int number,
        ReviewCardMonthRequest request, CancellationToken cancellationToken) =>
        ReviewImportMonthsCoreAsync(batchId, request.Month, [new(number, request.Version)],
            requireMatchingForecast: false, cancellationToken);

    /// <inheritdoc />
    public Task<ImportBatchDetail> ReviewImportMonthsAsync(Guid batchId, ReviewCardMonthBatchRequest request,
        CancellationToken cancellationToken) =>
        ReviewImportMonthsCoreAsync(batchId, request.Month, request.Items, requireMatchingForecast: true, cancellationToken);

    private async Task<ImportBatchDetail> ReviewImportMonthsCoreAsync(Guid batchId, DateOnly month,
        IReadOnlyList<ReviewCardMonthSelection> selections, bool requireMatchingForecast, CancellationToken cancellationToken)
    {
        try
        {
            await store.InTransactionAsync(async () =>
            {
                foreach (var selection in selections)
                {
                    var item = await store.GetItemAsync(batchId, selection.Number, cancellationToken);
                    var movement = ReadMovement(item);
                    if (requireMatchingForecast && movement.Card?.ForecastBillingMonth != month)
                    {
                        throw new ConflictException("Um dos itens já não corresponde à previsão selecionada.");
                    }
                    await ReviewImportItemAsync(item, movement, new(month, selection.Version), requireMatchingForecast, cancellationToken);
                }
                await store.SaveAsync(cancellationToken);
            }, cancellationToken);
        }
        catch (ImportWriteException exception) when (exception.IsConcurrencyConflict)
        {
            throw new ConflictException("O lançamento mudou. Confira o mês atualizado.");
        }
        return await GetAsync(batchId, cancellationToken);
    }

    private async Task ReviewImportItemAsync(ImportBatchItem item, IngestionMovementInput movement,
        ReviewCardMonthRequest request, bool requireMatchingForecast, CancellationToken cancellationToken)
    {
        var reference = await GetBillingMonthReferenceAsync(item, movement, ReadIssues(item), cancellationToken)
            ?? throw new ConflictException("Este item não está disponível para revisão de mês.");
        if (reference.TransactionId is int id)
        {
            var entry = await store.FindTransactionAsync(id, cancellationToken)
                ?? throw new ConflictException("O lançamento vinculado foi excluído.");
            await EnsureCardExpenseAsync(entry, cancellationToken);
            if (requireMatchingForecast && entry.ReviewedBillingMonth != request.Month &&
                (entry.ReviewedBillingMonth.HasValue || entry.BillingDueDate.HasValue || entry.BillingForecastMonth != request.Month))
            {
                throw new ConflictException("A previsão de um dos lançamentos mudou. Consulte o mês atual antes de confirmar.");
            }
            EnsureReviewVersion(entry, request);
            RecordBillingMonth(entry, request.Month, movement.Card?.ForecastBillingMonth, item);
            await store.MarkProvisionalItemsReviewedAsync(id, cancellationToken);
            if (item.Status is ImportItemStatus.Provisional or ImportItemStatus.NeedsReview)
            {
                item.Status = ImportItemStatus.AlreadyImported;
                item.TransactionId = id;
                item.Issues = null;
            }
            return;
        }

        if (reference.AppliedFingerprint is not null || IsSuperseded(item, reference))
        {
            throw new ConflictException("O item foi substituído por outra leitura ou seu lançamento foi excluído.");
        }
        ValidateReviewMonth(request.Month, movement.Card?.PurchaseDate ?? movement.MovementDate);
        item.ReviewedBillingMonth = request.Month;
        await ApplyAsync(item, null, cancellationToken);
    }

    private async Task<CardMonthReviewOption?> ReadBillingMonthReviewAsync(ImportBatchItem item,
        IngestionMovementInput movement, IngestionIssue[] issues, CancellationToken cancellationToken)
    {
        var reference = await GetBillingMonthReferenceAsync(item, movement, issues, cancellationToken);
        if (reference?.TransactionId is int id)
        {
            var entry = await store.FindTransactionAsync(id, cancellationToken);
            return entry is { Type: TransactionType.Expense, TransactionDate: DateOnly purchase }
                ? new(entry.ReviewedBillingMonth ?? MonthOf(entry.BillingDueDate) ?? entry.BillingForecastMonth, purchase, entry.Version) : null;
        }
        return reference is not null && reference.AppliedFingerprint is null && !IsSuperseded(item, reference)
            ? new(movement.Card?.ForecastBillingMonth, movement.Card?.PurchaseDate ?? movement.MovementDate, null) : null;
    }

    private async Task<IngestionMovementReference?> GetBillingMonthReferenceAsync(ImportBatchItem item,
        IngestionMovementInput movement, IngestionIssue[] issues, CancellationToken cancellationToken)
    {
        if (movement.OperationHint != IngestionOperationHint.CardCharge || movement.Card is null ||
            !(item.Status is ImportItemStatus.Provisional or ImportItemStatus.Imported or ImportItemStatus.AlreadyImported ||
              CanConfirmBillingDate(item, movement, issues)))
        {
            return null;
        }
        return await store.GetReferenceAsync(movement, cancellationToken);
    }

    private async Task EnsureCardExpenseAsync(Transaction entry, CancellationToken cancellationToken)
    {
        if (entry.Type != TransactionType.Expense || entry.AccountId is not int accountId ||
            await store.ListAccountKindsAsync([accountId], cancellationToken) is not [{ Kind: IngestionAccountKind.CreditCard }])
        {
            throw new ConflictException("A revisão de mês está disponível para despesas de cartão.");
        }
    }

    private static void EnsureReviewVersion(Transaction entry, ReviewCardMonthRequest request)
    {
        if (entry.ReviewedBillingMonth != request.Month && entry.Version != request.Version)
        {
            throw new ConflictException("O lançamento mudou. Confira o mês atualizado.");
        }
    }

    private void RecordBillingMonth(Transaction entry, DateOnly month, DateOnly? suggested, ImportBatchItem? item = null)
    {
        ValidateReviewMonth(month, entry.TransactionDate);
        if (entry.ReviewedBillingMonth == month) return;

        DateOnly? previous = entry.ReviewedBillingMonth ?? MonthOf(entry.BillingDueDate) ?? entry.BillingForecastMonth;
        var kind = (previous ?? suggested) is not DateOnly proposal ? CardMonthDecisionKind.Assigned
            : proposal == month ? CardMonthDecisionKind.Confirmed : CardMonthDecisionKind.Corrected;
        AddMonthDecision(entry, month, previous, suggested, kind, item);
        entry.ReviewedBillingMonth = month;
    }

    private void AddMonthDecision(Transaction entry, DateOnly month, DateOnly? previous, DateOnly? suggested,
        CardMonthDecisionKind kind, ImportBatchItem? item)
    {
        var source = item is null ? null : ReadMovement(item).Card;
        store.Add(new CardMonthDecision
        {
            WorkspaceId = store.WorkspaceId, TransactionId = entry.Id, BatchId = item?.BatchId, ItemNumber = item?.Number,
            PreviousMonth = previous, SuggestedMonth = suggested, SelectedMonth = month, DecidedAt = clock.GetUtcNow(),
            SuggestionEvidence = source?.ForecastEvidence ?? entry.BillingForecastEvidence,
            SuggestionRuleVersion = source?.ForecastRuleVersion ?? entry.BillingForecastRuleVersion,
            Kind = kind
        });
    }

    private static DateOnly? MonthOf(DateOnly? date) =>
        date is DateOnly value ? new(value.Year, value.Month, IngestionMovementRules.MonthStartDay) : null;

    private static void ValidateReviewMonth(DateOnly month, DateOnly? purchaseDate)
    {
        if (month == DateOnly.MinValue || month.Day != IngestionMovementRules.MonthStartDay || month < MonthOf(purchaseDate))
        {
            throw new BusinessException("Selecione um mês igual ou posterior ao mês da compra.");
        }
    }
}
