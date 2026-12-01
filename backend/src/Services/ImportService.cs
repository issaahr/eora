using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Entities.Ingestion;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Rules;
using HouseholdExpenseManager.Api.Services.Interfaces;

namespace HouseholdExpenseManager.Api.Services;

/// <inheritdoc />
internal sealed class ImportService(
    IImportStore store, IIngestionNormalizer normalizer, IIngestionReferenceStore references) : IImportService
{
    /// <inheritdoc />
    public async Task<Guid> RecordAsync(Guid sourceId, IReadOnlyList<IngestionMovementInput> movements, CancellationToken cancellationToken)
    {
        if (movements.Count is < 1 or > ImportBatchRules.MaxMovements || movements.Any(movement => movement.SourceRef != sourceId))
        {
            throw new ArgumentException($"O lote deve ter entre 1 e {ImportBatchRules.MaxMovements} movimentos da mesma origem.", nameof(movements));
        }
        if (!await references.SourceExistsAsync(sourceId, cancellationToken))
        {
            throw new NotFoundException("Origem de ingestão não encontrada.");
        }

        Guid batchId = Guid.NewGuid();
        Guid workspaceId = store.WorkspaceId;
        store.Add(new ImportBatch
        {
            Id = batchId,
            WorkspaceId = workspaceId,
            SourceId = sourceId,
            CreatedAt = DateTimeOffset.UtcNow,
            Items = movements.Select((movement, index) => new ImportBatchItem
            {
                BatchId = batchId, WorkspaceId = workspaceId, Number = index + 1,
                Payload = JsonSerializer.Serialize(movement), Status = ImportItemStatus.Pending
            }).ToList()
        });
        await store.SaveAsync(cancellationToken);
        return batchId;
    }

    /// <inheritdoc />
    public async Task<ImportBatchDetail> ProcessAsync(Guid batchId, CancellationToken cancellationToken)
    {
        var batch = await store.GetBatchAsync(batchId, cancellationToken);
        await store.MarkAttemptAsync(batchId, DateTimeOffset.UtcNow, cancellationToken);
        foreach (var item in batch.Items.Where(CanRetry).OrderBy(item => item.Number))
        {
            int originalAttempts = item.Attempts;
            try
            {
                await store.InTransactionAsync(async () =>
                {
                    var current = await store.GetItemAsync(batchId, item.Number, cancellationToken);
                    if (!CanRetry(current) || current.Attempts != originalAttempts)
                    {
                        return;
                    }
                    await ApplyAsync(current, null, cancellationToken);
                    await store.SaveAsync(cancellationToken);
                }, cancellationToken);
            }
            catch (ImportWriteException)
            {
                await RecordFailureAsync(batchId, item.Number, originalAttempts, cancellationToken);
            }
        }
        return await GetAsync(batchId, cancellationToken);
    }

    /// <inheritdoc />
    public Task<ImportBatchPage> ListAsync(int page, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(page);
        return store.ListAsync(page, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ImportBatchDetail> GetAsync(Guid batchId, CancellationToken cancellationToken)
    {
        var batch = await store.GetBatchAsync(batchId, cancellationToken);
        List<ImportItemResult> results = [];
        foreach (var item in batch.Items.OrderBy(item => item.Number))
        {
            var movement = ReadMovement(item);
            var issues = ReadIssues(item);
            List<ImportMatch> matches = [];
            if (item.Status == ImportItemStatus.PossibleDuplicate)
            {
                var binding = await references.ResolveAccountAsync(movement.SourceRef, movement.ExternalAccountRef, cancellationToken);
                if (binding is not null && await ProposeAsync(movement, binding.AccountId, cancellationToken) is { } proposed)
                {
                    var candidates = await store.FindMatchesAsync(movement.SourceRef, proposed, cancellationToken);
                    matches.AddRange(candidates.Select(entry => new ImportMatch(
                        entry.Id, entry.Description, FormatAmount(entry.Amount), entry.BillingDueDate ?? entry.TransactionDate,
                        entry.BillingDueDate is null ? proposed.BillingDueDate : null)));
                }
            }
            results.Add(new(item.Number, movement.Description ?? "", FormatAmount(movement.Amount),
                movement.Currency?.ToUpperInvariant() ?? "", movement.MovementDate,
                movement.Card?.ForecastBillingMonth, item.Status, item.Attempts, item.TransactionId, item.Reason?.ToString(),
                issues, matches, batch.SpreadsheetKey is not null && CanConfirmBillingDate(item, movement, issues)));
        }
        var summary = new ImportBatchSummary(batch.Id, batch.CreatedAt, batch.LastAttemptAt, results.Count,
            results.Count(item => item.Status is ImportItemStatus.Imported or ImportItemStatus.AlreadyImported),
            results.Count(item => item.Status == ImportItemStatus.Pending),
            results.Count(item => item.Status is ImportItemStatus.Provisional or ImportItemStatus.NeedsReview or ImportItemStatus.PossibleDuplicate),
            results.Count(item => item.Status is ImportItemStatus.Invalid or ImportItemStatus.Failed));
        return new(summary, results);
    }

    /// <inheritdoc />
    public async Task<ImportBatchDetail> ResolveAsync(
        Guid batchId, int number, ResolveImportItemRequest request, CancellationToken cancellationToken)
    {
        if (request is not ({ Decision: ImportReviewDecision.MatchExisting, TransactionId: > 0 } or
            { Decision: ImportReviewDecision.KeepSeparate, TransactionId: null }))
        {
            throw new ArgumentException("Decisão de revisão inválida.", nameof(request));
        }
        await store.InTransactionAsync(async () =>
        {
            var item = await store.GetItemAsync(batchId, number, cancellationToken);
            if (item.Status != ImportItemStatus.PossibleDuplicate)
            {
                throw new ConflictException("O item já foi resolvido ou não está em revisão de duplicata.");
            }
            await ApplyAsync(item, request, cancellationToken);
            await store.SaveAsync(cancellationToken);
        }, cancellationToken);
        return await GetAsync(batchId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ImportBatchDetail> ConfirmBillingDateAsync(Guid batchId, int number, ConfirmImportBillingDateRequest request,
        CancellationToken cancellationToken)
    {
        var batch = await store.GetBatchAsync(batchId, cancellationToken);
        if (batch.SpreadsheetKey is null)
        {
            throw new ConflictException("A confirmação manual do vencimento é disponível para lotes de planilha.");
        }

        await store.InTransactionAsync(async () =>
        {
            var item = await store.GetItemAsync(batchId, number, cancellationToken);
            var movement = ReadMovement(item);
            if (movement.Card is { BillingStatus: IngestionBillingStatus.Confirmed } confirmed &&
                confirmed.BillingDueDate == request.BillingDueDate)
            {
                return;
            }

            if (!CanConfirmBillingDate(item, movement, ReadIssues(item)) || movement.Card is not { } card)
            {
                throw new ConflictException("Este item não está pendente de confirmação de vencimento.");
            }
            if (request.BillingDueDate == DateOnly.MinValue || request.BillingDueDate < (card.PurchaseDate ?? movement.MovementDate))
            {
                throw new BusinessException("O vencimento da fatura deve ser igual ou posterior à data da compra.");
            }

            var updated = movement with
            {
                Card = card with { BillingStatus = IngestionBillingStatus.Confirmed, BillingDueDate = request.BillingDueDate }
            };
            item.Payload = JsonSerializer.Serialize(updated);
            await ApplyAsync(item, null, cancellationToken);
            await store.SaveAsync(cancellationToken);
        }, cancellationToken);
        return await GetAsync(batchId, cancellationToken);
    }

    private static IngestionIssue[] ReadIssues(ImportBatchItem item) =>
        item.Issues is null ? [] : JsonSerializer.Deserialize<IngestionIssue[]>(item.Issues)!;

    private static bool CanConfirmBillingDate(ImportBatchItem item, IngestionMovementInput movement, IngestionIssue[] issues) =>
        item.Status == ImportItemStatus.NeedsReview && movement.OperationHint == IngestionOperationHint.CardCharge &&
        movement.Card is { BillingStatus: IngestionBillingStatus.Unknown } &&
        issues is [{ Code: IngestionIssueCode.UnknownBillingMonth }];

    private async Task ApplyAsync(ImportBatchItem item, ResolveImportItemRequest? decision, CancellationToken cancellationToken)
    {
        var result = await normalizer.NormalizeAsync(ReadMovement(item), cancellationToken);
        item.Attempts++;
        item.Issues = result.Issues.Count == 0 ? null : JsonSerializer.Serialize(result.Issues);
        item.Reason = null;
        var candidate = result.Candidate;
        if (candidate is null)
        {
            item.Status = ImportItemStatus.Invalid;
            return;
        }

        var movement = candidate.Movement;
        if (candidate.AccountId is int linkedAccount && (await store.ListAccountKindsAsync([linkedAccount], cancellationToken)).Count > 1)
        {
            item.Issues = JsonSerializer.Serialize(new[]
            {
                new IngestionIssue(nameof(movement.ExternalAccountRef), IngestionIssueCode.AccountKindMismatch)
            });
            item.Status = ImportItemStatus.NeedsReview;
            return;
        }
        var paymentReview = result.Issues.Count == 1 &&
            result.Issues[0].Code == IngestionIssueCode.BillPaymentNeedsReconciliation;
        if (candidate.AccountId is not int accountId ||
            (result.Status == IngestionNormalizationStatus.NeedsReview && !paymentReview))
        {
            item.Status = ImportItemStatus.NeedsReview;
            return;
        }

        var reference = await store.GetReferenceAsync(movement, cancellationToken);
        if (movement.OperationHint == IngestionOperationHint.CardBillPayment && movement.Direction == IngestionDirection.Debit &&
            reference.TransactionId is int paymentId &&
            await store.FindTransactionAsync(paymentId, cancellationToken) is { Type: TransactionType.Transfer } &&
            SetAppliedResult(item, reference, Fingerprint(CreateEntry(movement, accountId), null)))
        {
            return;
        }
        if (movement.Card?.BillingStatus == IngestionBillingStatus.Forecast)
        {
            item.Status = reference.TransactionId.HasValue ? ImportItemStatus.AlreadyImported : ImportItemStatus.Provisional;
            item.TransactionId = reference.TransactionId;
            return;
        }
        var proposed = await ProposeAsync(movement, accountId, cancellationToken);
        if (proposed is null)
        {
            item.Status = ImportItemStatus.NeedsReview;
            item.Reason = ImportItemReason.BillCoverageIncomplete;
            return;
        }
        item.Issues = null;

        string fingerprint = Fingerprint(proposed, movement.BillPayment?.BillingDueDate);
        if (SetAppliedResult(item, reference, fingerprint))
        {
            return;
        }

        var matches = await store.FindMatchesAsync(movement.SourceRef, proposed, cancellationToken);
        var payer = await PreparePayerReferenceAsync(movement, proposed, cancellationToken);
        if (payer is { Reference.AppliedFingerprint: not null })
        {
            await ReconcileAppliedDebitAsync(item, reference, proposed, fingerprint, payer, matches, cancellationToken);
            return;
        }
        if (decision is null && matches.Count != 0)
        {
            item.Status = ImportItemStatus.PossibleDuplicate;
            item.Reason = ImportItemReason.PossibleDuplicate;
            return;
        }
        if (decision?.Decision == ImportReviewDecision.MatchExisting)
        {
            var match = matches.SingleOrDefault(entry => entry.Id == decision.TransactionId)
                ?? throw new ConflictException("O lançamento selecionado mudou. Consulte as correspondências atuais.");
            if (match.BillingDueDate is null && proposed.BillingDueDate is { } dueDate)
            {
                var current = await store.FindTransactionAsync(match.Id, cancellationToken);
                if (current is null || current.Version != match.Version)
                {
                    throw new ConflictException("O lançamento selecionado mudou. Consulte as correspondências atuais.");
                }
                current.BillingDueDate = dueDate;
            }
            Link(item, reference, match.Id, fingerprint, ImportItemStatus.AlreadyImported);
            LinkPayer(payer, match.Id);
            return;
        }
        if (proposed.Type == TransactionType.Expense)
        {
            proposed.CategoryId = await SuggestCategoryAsync(movement, cancellationToken);
        }
        store.Add(proposed);
        await store.SaveAsync(cancellationToken);
        Link(item, reference, proposed.Id, fingerprint, ImportItemStatus.Imported);
        LinkPayer(payer, proposed.Id);
    }

    private async Task<int?> SuggestCategoryAsync(IngestionMovementInput movement, CancellationToken cancellationToken)
    {
        if (movement.SuggestedCategory is { } name &&
            await store.FindCategoryAsync(Category.NormalizeName(name), cancellationToken) is int sourceCategoryId)
        {
            return sourceCategoryId;
        }

        const int conflictingChoiceCount = 2;
        var choices = await store.FindManualCategoryChoicesAsync(movement.Description, conflictingChoiceCount, cancellationToken);
        return choices.Count == 1 ? choices[0] : null;
    }

    private async Task<PayerReference?> PreparePayerReferenceAsync(
        IngestionMovementInput movement, Transaction proposed, CancellationToken cancellationToken)
    {
        if (movement.BillPayment is not { PayerDebit: { } debit } bill)
        {
            return null;
        }
        var payerMovement = movement with
        {
            ExternalAccountRef = bill.PayerExternalAccountRef,
            ExternalMovementRef = debit.ExternalMovementRef,
            MovementDate = debit.MovementDate,
            Direction = IngestionDirection.Debit,
            OperationHint = null,
            BillPayment = null
        };
        await references.RegisterMovementReferenceAsync(payerMovement.SourceRef, payerMovement.ExternalAccountRef,
            payerMovement.ExternalMovementRef, cancellationToken);
        return new(await store.GetReferenceAsync(payerMovement, cancellationToken),
            Fingerprint(CreateEntry(payerMovement, proposed.AccountId!.Value), null));
    }

    private async Task ReconcileAppliedDebitAsync(ImportBatchItem item, IngestionMovementReference cardReference,
        Transaction proposed, string fingerprint, PayerReference payer, IReadOnlyList<Transaction> matches,
        CancellationToken cancellationToken)
    {
        var existing = payer.Reference.TransactionId is int id
            ? await store.FindTransactionAsync(id, cancellationToken)
            : null;
        if (existing is not null && payer.Reference.AppliedFingerprint == payer.Fingerprint)
        {
            if (existing.Type == TransactionType.Transfer && existing.AccountId == proposed.AccountId &&
                existing.DestinationAccountId == proposed.DestinationAccountId &&
                existing.Amount == proposed.Amount && existing.TransactionDate == proposed.TransactionDate)
            {
                Link(item, cardReference, existing.Id, fingerprint, ImportItemStatus.AlreadyImported);
                return;
            }
            if (matches.Count == 0 && Fingerprint(existing, null) == payer.Fingerprint)
            {
                existing.Type = TransactionType.Transfer;
                existing.DestinationAccountId = proposed.DestinationAccountId;
                Link(item, cardReference, existing.Id, fingerprint, ImportItemStatus.AlreadyImported);
                return;
            }
        }
        item.Status = ImportItemStatus.NeedsReview;
        item.Reason = ImportItemReason.BillPaymentConflict;
    }

    private async Task<Transaction?> ProposeAsync(IngestionMovementInput movement, int accountId, CancellationToken cancellationToken)
    {
        var transaction = CreateEntry(movement, accountId);
        if (movement.OperationHint != IngestionOperationHint.CardBillPayment)
        {
            return transaction;
        }

        if (movement.BillPayment is not { } bill ||
            await references.ResolveAccountAsync(movement.SourceRef, movement.ExternalAccountRef, cancellationToken)
                is not { Kind: IngestionAccountKind.CreditCard } ||
            await references.ResolveAccountAsync(movement.SourceRef, bill.PayerExternalAccountRef, cancellationToken)
                is not { Kind: IngestionAccountKind.BankAccount } payer ||
            payer.AccountId == accountId ||
            !await store.HasBillCoverageAsync(movement, accountId, bill, cancellationToken))
        {
            return null;
        }
        transaction.AccountId = payer.AccountId;
        transaction.DestinationAccountId = accountId;
        transaction.Type = TransactionType.Transfer;
        transaction.TransactionDate = bill.PayerDebit?.MovementDate ?? movement.MovementDate;
        return transaction;
    }

    private Transaction CreateEntry(IngestionMovementInput movement, int accountId) => new()
    {
        WorkspaceId = store.WorkspaceId,
        AccountId = accountId,
        Description = movement.Description,
        Amount = movement.Amount,
        TransactionDate = movement.Card?.PurchaseDate ?? movement.MovementDate,
        BillingDueDate = movement.Card?.BillingDueDate,
        Type = movement.Direction == IngestionDirection.Debit ? TransactionType.Expense : TransactionType.Income
    };

    private static bool SetAppliedResult(ImportBatchItem item, IngestionMovementReference reference, string fingerprint)
    {
        if (reference.AppliedFingerprint is not { } applied)
        {
            return false;
        }
        item.TransactionId = reference.TransactionId;
        item.Reason = reference.TransactionId is null ? ImportItemReason.LedgerEntryRemoved :
            applied == fingerprint ? null : ImportItemReason.SourceMovementChanged;
        item.Status = item.Reason is null ? ImportItemStatus.AlreadyImported : ImportItemStatus.NeedsReview;
        item.Issues = null;
        return true;
    }

    private sealed record PayerReference(IngestionMovementReference Reference, string Fingerprint);

    private static void LinkPayer(PayerReference? payer, int id)
    {
        if (payer is not null)
        {
            payer.Reference.TransactionId = id;
            payer.Reference.AppliedFingerprint = payer.Fingerprint;
        }
    }

    private Task RecordFailureAsync(Guid batchId, int number, int originalAttempts, CancellationToken cancellationToken) =>
        store.InTransactionAsync(async () =>
        {
            var item = await store.GetItemAsync(batchId, number, cancellationToken);
            if (CanRetry(item) && item.Attempts == originalAttempts)
            {
                item.Attempts++;
                item.Status = ImportItemStatus.Failed;
                item.Reason = ImportItemReason.ProcessingFailed;
                item.Issues = null;
                await store.SaveAsync(cancellationToken);
            }
        }, cancellationToken);

    private static void Link(ImportBatchItem item, IngestionMovementReference reference, int id, string fingerprint, ImportItemStatus status)
    {
        reference.TransactionId = id;
        reference.AppliedFingerprint = fingerprint;
        item.TransactionId = id;
        item.Status = status;
    }

    private static bool CanRetry(ImportBatchItem item) => item.Status is not
        (ImportItemStatus.Imported or ImportItemStatus.AlreadyImported or
         ImportItemStatus.Invalid or ImportItemStatus.PossibleDuplicate);

    private static IngestionMovementInput ReadMovement(ImportBatchItem item) =>
        JsonSerializer.Deserialize<IngestionMovementInput>(item.Payload)!;

    private static string FormatAmount(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Fingerprint(Transaction transaction, DateOnly? paymentDueDate)
    {
        var fields = JsonSerializer.SerializeToUtf8Bytes(new
        {
            transaction.AccountId, transaction.DestinationAccountId, transaction.TransactionDate,
            transaction.BillingDueDate, paymentDueDate, transaction.Type, Amount = FormatAmount(transaction.Amount)
        });
        return Convert.ToHexString(SHA256.HashData(fields));
    }
}
