using System.Globalization;
using System.Text.Json;
using Eora.Api.DTOs.Ingestion;
using Eora.Api.Entities;
using Eora.Api.Entities.Ingestion;
using Eora.Api.Enums;
using Eora.Api.Exceptions;
using Eora.Api.Rules;
using Eora.Api.Services.Interfaces;
using static Eora.Api.Services.ImportLedgerMovement;

namespace Eora.Api.Services;

/// <inheritdoc />
internal sealed partial class ImportService(
    IImportStore store, IIngestionNormalizer normalizer, IIngestionReferenceStore references,
    BillPaymentReconciler billPayments, TimeProvider clock) : IImportService
{
    /// <inheritdoc />
    public async Task<Guid> RecordAsync(Guid sourceId, IReadOnlyList<IngestionMovementInput> movements,
        CancellationToken cancellationToken, Guid? batchIdentity = null)
    {
        if (movements.Count is < 1 or > ImportBatchRules.MaxMovements || movements.Any(movement => movement.SourceRef != sourceId))
        {
            throw new ArgumentException($"O lote deve ter entre 1 e {ImportBatchRules.MaxMovements} movimentos da mesma origem.", nameof(movements));
        }
        if (!await references.SourceExistsAsync(sourceId, cancellationToken))
        {
            throw new NotFoundException("Origem de ingestão não encontrada.");
        }

        Guid batchId = batchIdentity ?? Guid.NewGuid();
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
    public async Task<ImportBatchDetail> ProcessAsync(Guid batchId, CancellationToken cancellationToken, IReadOnlySet<int>? skipItems = null)
    {
        var batch = await store.GetBatchAsync(batchId, cancellationToken);
        await store.MarkAttemptAsync(batchId, DateTimeOffset.UtcNow, cancellationToken);
        foreach (var item in batch.Items.Where(CanRetry).OrderBy(item => item.Number))
        {
            if (skipItems?.Contains(item.Number) == true) continue;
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
            var choices = OperationChoices(item, movement, issues);
            var reviewReference = item.Status == ImportItemStatus.PossibleDuplicate ||
                item.Reason == ImportItemReason.SourceChangeSuperseded || choices.Length > 0 || CanConfirmBillingDate(item, movement, issues)
                ? await store.GetReferenceAsync(movement, cancellationToken)
                : await GetSourceChangeReferenceAsync(item, movement, cancellationToken);
            bool superseded = reviewReference is not null && IsSuperseded(item, reviewReference);
            var page = !superseded && item.Status == ImportItemStatus.PossibleDuplicate
                ? await ReadMatchesAsync(item, movement, 0, cancellationToken) : new ImportMatchPage([], false);
            var change = item.Reason == ImportItemReason.SourceMovementChanged && !superseded
                ? await ReadSourceChangeAsync(item, movement, cancellationToken)
                : null;
            Guid? currentBatch = superseded ? await store.FindBatchByOrderAsync(reviewReference!.LastObservedBatchOrder, cancellationToken) : null;
            var reviewedOperation = movement.ReviewedOperation;
            results.Add(new(item.Number, movement.Description ?? "", FormatAmount(movement.Amount),
                movement.Currency?.ToUpperInvariant() ?? "", movement.MovementDate,
                movement.Card?.ForecastBillingMonth, superseded ? ImportItemStatus.ReviewedOutsideLedger : item.Status, item.Attempts, item.TransactionId,
                superseded ? ImportItemReason.SourceChangeSuperseded : item.Reason,
                issues, page.Matches, !superseded && batch.SpreadsheetKey is not null && CanConfirmBillingDate(item, movement, issues),
                change is { } current
                    ? new ImportSourceChange(current.Entry.Version, FinancialValues(current.Entry), FinancialValues(current.Proposed) with
                    {
                        AmountDecimal = FormatAmount(ReviewedAmount(current.Entry, current.Proposed, reviewReference!)),
                        Description = ReviewedDescription(current.Entry, current.Proposed, reviewReference!),
                        Date = ReviewedDate(current.Entry, current.Proposed, reviewReference!)
                    })
                    : null, superseded ? null : await ReadBillingMonthReviewAsync(item, movement, issues, cancellationToken),
                movement.Card?.ForecastEvidence, superseded ? [] : choices, reviewedOperation,
                MonthOf((movement.Card ?? movement.StatementEvidence)?.BillingDueDate), currentBatch, movement.Card?.MonthIssue, page.HasNext));
        }
        var summary = new ImportBatchSummary(batch.Id, batch.CreatedAt, batch.LastAttemptAt, results.Count,
            results.Count(item => item.Status is ImportItemStatus.Imported or ImportItemStatus.AlreadyImported),
            results.Count(item => item.Status == ImportItemStatus.Pending),
            results.Count(item => item.Status is ImportItemStatus.Provisional or ImportItemStatus.NeedsReview or ImportItemStatus.PossibleDuplicate),
            results.Count(item => item.Status is ImportItemStatus.Invalid or ImportItemStatus.Failed));
        return new(summary, results);
    }

    /// <inheritdoc />
    public async Task<ImportMatchPage> GetMatchesAsync(Guid batchId, int number, int afterId, CancellationToken cancellationToken)
    {
        var item = await store.GetItemAsync(batchId, number, cancellationToken);
        var movement = ReadMovement(item);
        if (item.Status != ImportItemStatus.PossibleDuplicate ||
            IsSuperseded(item, await store.GetReferenceAsync(movement, cancellationToken)))
            throw new ConflictException("A revisão de duplicata mudou. Consulte o lote.");
        return await ReadMatchesAsync(item, movement, afterId, cancellationToken);
    }

    private async Task<ImportMatchPage> ReadMatchesAsync(ImportBatchItem item, IngestionMovementInput movement,
        int afterId, CancellationToken cancellationToken)
    {
        var binding = await references.ResolveAccountAsync(movement.SourceRef, movement.ExternalAccountRef, cancellationToken);
        if (binding is null || await billPayments.ProposeAsync(movement, binding.AccountId, cancellationToken) is not { } proposed)
            return new([], false);
        var candidates = await store.FindMatchesAsync(movement.SourceRef, item.BatchId, proposed, cancellationToken, afterId);
        return new(candidates.Take(ImportBatchRules.MatchPageSize).Select(entry => new ImportMatch(
            entry.Id, entry.Description, FormatAmount(entry.Amount), entry.BillingDueDate ?? entry.TransactionDate,
            !entry.IsStricken && entry.BillingDueDate is null ? proposed.BillingDueDate : null, entry.IsStricken)).ToArray(),
            candidates.Count > ImportBatchRules.MatchPageSize);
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

    /// <inheritdoc />
    public async Task<ImportBatchDetail> ResolveSourceChangeAsync(Guid batchId, int number,
        ResolveImportSourceChangeRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await store.InTransactionAsync(async () =>
            {
                var item = await store.GetItemAsync(batchId, number, cancellationToken);
                var movement = ReadMovement(item);
                var reference = await GetSourceChangeReferenceAsync(item, movement, cancellationToken);
                if (reference is null || IsSuperseded(item, reference))
                {
                    throw new ConflictException("Este lote não contém a revisão mais recente da origem.");
                }
                var change = await ReadSourceChangeAsync(item, movement, cancellationToken);
                if (change is not { } current || current.Entry.Version != request.Version)
                {
                    throw new ConflictException("O lançamento mudou. Confira a revisão atual.");
                }

                if (reference.TransactionId != current.Entry.Id)
                {
                    throw new ConflictException("O vínculo do lançamento mudou. Confira a revisão atual.");
                }
                if (request.AcceptUpdate == true)
                {
                    current.Entry.Description = ReviewedDescription(current.Entry, current.Proposed, reference);
                    current.Entry.Amount = ReviewedAmount(current.Entry, current.Proposed, reference);
                    current.Entry.TransactionDate = ReviewedDate(current.Entry, current.Proposed, reference);
                    if (current.Proposed.BillingDueDate < current.Entry.TransactionDate)
                        throw new ConflictException("Confira a data da compra antes de aplicar o vencimento da origem.");
                    current.Entry.BillingDueDate = current.Proposed.BillingDueDate;
                    if (current.Entry.ReviewedBillingMonth is DateOnly reviewed &&
                        MonthOf(current.Proposed.BillingDueDate) is DateOnly originMonth && originMonth != reviewed)
                    {
                        AddMonthDecision(current.Entry, originMonth, reviewed, current.Entry.BillingForecastMonth,
                            CardMonthDecisionKind.Corrected, item);
                        current.Entry.ReviewedBillingMonth = null;
                    }
                    CopyBillingForecast(current.Entry, current.Proposed.BillingForecastMonth,
                        current.Proposed.BillingForecastEvidence, current.Proposed.BillingForecastRuleVersion);
                    if (current.Proposed.BillingDueDate.HasValue)
                    {
                        await store.MarkProvisionalItemsReviewedAsync(current.Entry.Id, cancellationToken);
                    }
                }
                if (reference.EditedSourceDescription is not null) reference.EditedSourceDescription = current.Proposed.Description;
                reference.ReviewedSourceAmount = current.Proposed.Amount;
                reference.ReviewedSourceDate = current.Proposed.TransactionDate;
                var status = current.Entry is
                    { BillingDueDate: null, ReviewedBillingMonth: null, BillingForecastMonth: not null }
                    ? ImportItemStatus.Provisional : ImportItemStatus.AlreadyImported;
                var paymentDue = current.Proposed.Type == TransactionType.Transfer ? movement.BillPayment?.BillingDueDate : null;
                Link(item, reference, current.Entry.Id, Fingerprint(current.Proposed, paymentDue), status);
                item.Reason = request.AcceptUpdate == true ? null : ImportItemReason.SourceChangeDismissed;
                await store.SaveAsync(cancellationToken);
            }, cancellationToken);
        }
        catch (ImportWriteException exception) when (exception.IsConcurrencyConflict)
        {
            throw new ConflictException("O lançamento mudou. Confira a revisão atual.");
        }
        return await GetAsync(batchId, cancellationToken);
    }

    private async Task<(Transaction Entry, Transaction Proposed)?> ReadSourceChangeAsync(
        ImportBatchItem item, IngestionMovementInput movement, CancellationToken cancellationToken)
    {
        if (item.TransactionId is not int transactionId)
        {
            return null;
        }
        movement = movement with { Description = movement.Description.Trim() };
        var binding = await references.ResolveAccountAsync(movement.SourceRef, movement.ExternalAccountRef, cancellationToken);
        var entry = await store.FindTransactionAsync(transactionId, cancellationToken);
        if (entry?.Type == TransactionType.Transfer && binding is not null)
        {
            var source = await store.GetReferenceAsync(movement, cancellationToken);
            var payment = await billPayments.ProposeAsync(movement, binding.AccountId, cancellationToken);
            if (payment?.Type == TransactionType.Transfer && payment.AccountId == entry.AccountId &&
                payment.DestinationAccountId == entry.DestinationAccountId)
                return (entry, payment);
            // A referência do débito pagador descreve só uma ponta da transferência já conciliada.
            var debit = CreateEntry(movement, binding.AccountId, store.WorkspaceId);
            if (binding.AccountId == entry.AccountId && source.AppliedFingerprint == Fingerprint(debit, null))
                return (entry, debit);
            return null;
        }
        if (binding is null || entry is null || entry.AccountId != binding.AccountId ||
            movement.OperationHint == IngestionOperationHint.CardBillPayment)
        {
            return null;
        }
        var proposed = CreateEntry(movement, binding.AccountId, store.WorkspaceId);
        if (movement.Card?.BillingStatus == IngestionBillingStatus.Forecast && entry.BillingDueDate.HasValue)
        {
            // Uma previsão posterior não reabre uma fatura que já tem vencimento confirmado.
            proposed.BillingDueDate = entry.BillingDueDate;
            CopyBillingForecast(proposed, null, null, null);
        }
        return proposed.Type == entry.Type ? (entry, proposed) : null;
    }

    private async Task<IngestionMovementReference?> GetSourceChangeReferenceAsync(
        ImportBatchItem item, IngestionMovementInput movement, CancellationToken cancellationToken) =>
        item.Reason == ImportItemReason.SourceMovementChanged
            ? await store.GetReferenceAsync(movement, cancellationToken)
            : null;

    private static bool IsSuperseded(ImportBatchItem item, IngestionMovementReference reference) =>
        (item.Batch.ObservationOrder, item.Number).CompareTo(
            (reference.LastObservedBatchOrder, reference.LastObservedItemNumber)) < 0;

    private static string ReviewedDescription(Transaction entry, Transaction proposed, IngestionMovementReference reference) =>
        reference.EditedSourceDescription is { } original && original != proposed.Description ? proposed.Description : entry.Description;

    private static decimal ReviewedAmount(Transaction entry, Transaction proposed, IngestionMovementReference reference) =>
        reference.ReviewedSourceAmount == proposed.Amount ? entry.Amount : proposed.Amount;

    private static DateOnly? ReviewedDate(Transaction entry, Transaction proposed, IngestionMovementReference reference) =>
        reference.ReviewedSourceDate == proposed.TransactionDate ? entry.TransactionDate : proposed.TransactionDate;

    private static ImportFinancialValues FinancialValues(Transaction entry) =>
        new(FormatAmount(entry.Amount), entry.TransactionDate, entry.BillingDueDate, entry.ReviewedBillingMonth,
            entry.BillingForecastMonth, entry.Description);

    private static bool CanConfirmBillingDate(ImportBatchItem item, IngestionMovementInput movement, IngestionIssue[] issues) =>
        item.Status == ImportItemStatus.NeedsReview && movement.OperationHint == IngestionOperationHint.CardCharge &&
        movement.Card is { BillingStatus: IngestionBillingStatus.Unknown } &&
        issues is [{ Code: IngestionIssueCode.UnknownBillingMonth }];

    private async Task ApplyAsync(ImportBatchItem item, ResolveImportItemRequest? decision, CancellationToken cancellationToken)
    {
        var input = ReadMovement(item);
        var result = await normalizer.NormalizeAsync(input, cancellationToken);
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
        var reference = candidate.AccountId.HasValue ? await store.GetReferenceAsync(movement, cancellationToken) : null;
        if (reference is not null)
        {
            if (IsSuperseded(item, reference))
            {
                if (decision is not null)
                    throw new ConflictException("Uma leitura mais recente substituiu esta revisão.");
                item.Status = ImportItemStatus.ReviewedOutsideLedger;
                item.Reason = ImportItemReason.SourceChangeSuperseded;
                item.TransactionId = reference.TransactionId;
                item.Issues = null;
                return;
            }
            if (reference.LastObservedBatchOrder > 0 &&
                (reference.LastObservedBatchOrder, reference.LastObservedItemNumber) != (item.Batch.ObservationOrder, item.Number))
                await store.CloseDuplicateReviewAsync(reference.LastObservedBatchOrder, reference.LastObservedItemNumber, cancellationToken);
            reference.LastObservedBatchOrder = item.Batch.ObservationOrder;
            reference.LastObservedItemNumber = item.Number;
        }
        if (reference?.TransactionId is int linkedId && await store.IsStrickenAsync(linkedId, cancellationToken))
        {
            item.TransactionId = linkedId;
            item.Status = ImportItemStatus.ReviewedOutsideLedger;
            item.Issues = null;
            return;
        }
        if (reference?.ReviewedOperation is { } treatment)
        {
            movement = ApplyDecision(input, treatment);
            item.Payload = JsonSerializer.Serialize(movement);
            if (treatment is CardOperationDecision.RecordBillPayment or CardOperationDecision.RecordReversal or CardOperationDecision.RecordAdjustment)
            {
                item.Status = ImportItemStatus.ReviewedOutsideLedger;
                item.Issues = null;
                return;
            }
            result = await normalizer.NormalizeAsync(movement, cancellationToken);
            item.Issues = result.Issues.Count == 0 ? null : JsonSerializer.Serialize(result.Issues);
            candidate = result.Candidate ?? throw new ConflictException("Confira os dados da cobrança antes de gravar.");
        }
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
        bool unknownBillingMonth = result.Issues is [{ Code: IngestionIssueCode.UnknownBillingMonth }];
        bool billingMonthSelected = item.ReviewedBillingMonth.HasValue && unknownBillingMonth;
        bool changedEditedDescription = reference?.EditedSourceDescription is { } previousDescription &&
            previousDescription != movement.Description;
        if (unknownBillingMonth && reference?.TransactionId is int reviewedId &&
            await store.FindTransactionAsync(reviewedId, cancellationToken) is
                { ReviewedBillingMonth: not null } reviewedEntry && reviewedEntry.AccountId == candidate.AccountId)
        {
            var reviewedFingerprint = Fingerprint(CreateEntry(movement, reviewedEntry.AccountId!.Value, store.WorkspaceId), null);
            if (reference.AppliedFingerprint == reviewedFingerprint || reference.ReviewedSourceDate.HasValue)
            {
                SetAppliedResult(item, reference, reviewedFingerprint, changedEditedDescription);
                return;
            }
        }
        if (reference is null || candidate.AccountId is not int accountId ||
            (result.Status == IngestionNormalizationStatus.NeedsReview && !paymentReview && !billingMonthSelected))
        {
            item.Status = ImportItemStatus.NeedsReview;
            return;
        }

        if (movement.OperationHint == IngestionOperationHint.CardBillPayment && movement.Direction == IngestionDirection.Debit &&
            reference.TransactionId is int paymentId &&
            await store.FindTransactionAsync(paymentId, cancellationToken) is { Type: TransactionType.Transfer } &&
            SetAppliedResult(item, reference, Fingerprint(CreateEntry(movement, accountId, store.WorkspaceId), null), changedEditedDescription))
        {
            return;
        }
        if (movement.Card?.BillingStatus == IngestionBillingStatus.Forecast && reference.TransactionId is int forecastId)
        {
            var existing = await store.FindTransactionAsync(forecastId, cancellationToken);
            if (reference.ReviewedSourceDate.HasValue && existing is not null &&
                (changedEditedDescription || reference.ReviewedSourceDate != (movement.Card.PurchaseDate ?? movement.MovementDate) ||
                    reference.ReviewedSourceAmount != movement.Amount))
            {
                SetAppliedResult(item, reference, Fingerprint(CreateEntry(movement, accountId, store.WorkspaceId), null), true);
                return;
            }
            if (existing is { BillingDueDate: null, ReviewedBillingMonth: null, BillingForecastMonth: not null })
            {
                var forecastFingerprint = Fingerprint(CreateEntry(movement, accountId, store.WorkspaceId), null);
                if ((reference.AppliedFingerprint != forecastFingerprint || changedEditedDescription) &&
                    SetAppliedResult(item, reference, forecastFingerprint, changedEditedDescription))
                {
                    return;
                }
                if (Fingerprint(existing, null) == forecastFingerprint)
                {
                    CopyBillingForecast(existing, movement.Card.ForecastBillingMonth,
                        movement.Card.ForecastEvidence, movement.Card.ForecastRuleVersion);
                }
                item.Status = ImportItemStatus.Provisional;
            }
            else
            {
                item.Status = ImportItemStatus.AlreadyImported;
            }
            item.TransactionId = forecastId;
            return;
        }
        var proposed = await billPayments.ProposeAsync(movement, accountId, cancellationToken);
        if (proposed is null)
        {
            item.Status = ImportItemStatus.NeedsReview;
            item.Reason = ImportItemReason.BillCoverageIncomplete;
            return;
        }
        item.Issues = null;

        string fingerprint = Fingerprint(proposed, movement.BillPayment?.BillingDueDate);
        if (!changedEditedDescription && proposed.BillingDueDate is DateOnly confirmedDue && reference.TransactionId is int existingId &&
            await store.FindTransactionAsync(existingId, cancellationToken) is
                { Type: TransactionType.Expense, BillingDueDate: null } existingCard &&
            (existingCard.BillingForecastMonth.HasValue || existingCard.ReviewedBillingMonth.HasValue) &&
            existingCard.AccountId == proposed.AccountId && existingCard.Amount == proposed.Amount &&
            existingCard.TransactionDate == proposed.TransactionDate &&
            (existingCard.ReviewedBillingMonth is null || existingCard.ReviewedBillingMonth == MonthOf(confirmedDue)))
        {
            if (existingCard.BillingForecastMonth is DateOnly suggested && MonthOf(confirmedDue) is DateOnly officialMonth)
            {
                AddMonthDecision(existingCard, officialMonth, existingCard.ReviewedBillingMonth ?? suggested, suggested,
                    officialMonth == suggested ? CardMonthDecisionKind.SourceConfirmed : CardMonthDecisionKind.SourceCorrected, item);
            }
            existingCard.BillingDueDate = confirmedDue;
            CopyBillingForecast(existingCard, null, null, null);
            await store.MarkProvisionalItemsReviewedAsync(existingId, cancellationToken);
            Link(item, reference, existingId, fingerprint, ImportItemStatus.AlreadyImported);
            return;
        }
        if (SetAppliedResult(item, reference, fingerprint, changedEditedDescription))
        {
            return;
        }

        var payer = await billPayments.PreparePayerReferenceAsync(movement, proposed, cancellationToken);
        if (payer is { Reference.AppliedFingerprint: not null })
        {
            var matches = await store.FindMatchesAsync(movement.SourceRef, item.BatchId, proposed, cancellationToken);
            if (await billPayments.ResolveAppliedDebitAsync(proposed, payer, matches, cancellationToken) is int reconciledId)
            {
                Link(item, reference, reconciledId, fingerprint, ImportItemStatus.AlreadyImported);
            }
            else
            {
                item.Status = ImportItemStatus.NeedsReview;
                item.Reason = ImportItemReason.BillPaymentConflict;
            }
            return;
        }
        if (decision is null && (await store.FindMatchesAsync(movement.SourceRef, item.BatchId, proposed, cancellationToken)).Count != 0)
        {
            item.Status = ImportItemStatus.PossibleDuplicate;
            item.Reason = ImportItemReason.PossibleDuplicate;
            return;
        }
        if (decision?.Decision == ImportReviewDecision.MatchExisting)
        {
            var match = (await store.FindMatchesAsync(movement.SourceRef, item.BatchId, proposed, cancellationToken,
                selectedId: decision.TransactionId)).SingleOrDefault()
                ?? throw new ConflictException("O lançamento selecionado mudou. Consulte as correspondências atuais.");
            reference.ReviewedSourceAmount = proposed.Amount;
            reference.ReviewedSourceDate = proposed.TransactionDate;
            if (await store.HasDescriptionEditAsync(match.Id, cancellationToken))
                reference.EditedSourceDescription = movement.Description;
            if (match.IsStricken)
            {
                Link(item, reference, match.Id, fingerprint, ImportItemStatus.ReviewedOutsideLedger);
                LinkPayer(payer, match.Id);
                return;
            }
            if ((match.BillingDueDate is null && proposed.BillingDueDate is not null) || item.ReviewedBillingMonth.HasValue)
            {
                var current = await store.FindTransactionAsync(match.Id, cancellationToken);
                if (current is null || current.Version != match.Version)
                {
                    throw new ConflictException("O lançamento selecionado mudou. Consulte as correspondências atuais.");
                }
                current.BillingDueDate ??= proposed.BillingDueDate;
                if (current.BillingDueDate.HasValue) CopyBillingForecast(current, null, null, null);
                if (item.ReviewedBillingMonth is DateOnly selected)
                {
                    if (current.ReviewedBillingMonth is DateOnly reviewed && reviewed != selected)
                    {
                        throw new ConflictException("O lançamento já tem outro mês revisado. Altere o mês no Histórico.");
                    }
                    RecordBillingMonth(current, selected, movement.Card?.ForecastBillingMonth, item);
                }
                await store.MarkProvisionalItemsReviewedAsync(current.Id, cancellationToken);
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
        if (item.ReviewedBillingMonth is DateOnly month)
        {
            RecordBillingMonth(proposed, month, movement.Card?.ForecastBillingMonth, item);
        }
        Link(item, reference, proposed.Id, fingerprint,
            proposed.BillingForecastMonth.HasValue && proposed.ReviewedBillingMonth is null
                ? ImportItemStatus.Provisional : ImportItemStatus.Imported);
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

    private static bool SetAppliedResult(ImportBatchItem item, IngestionMovementReference reference, string fingerprint, bool editedFieldChanged)
    {
        if (reference.AppliedFingerprint is not { } applied)
        {
            return false;
        }
        item.TransactionId = reference.TransactionId;
        item.Reason = reference.TransactionId is null ? ImportItemReason.LedgerEntryRemoved :
            applied == fingerprint && !editedFieldChanged ? null : ImportItemReason.SourceMovementChanged;
        item.Status = item.Reason is null ? ImportItemStatus.AlreadyImported : ImportItemStatus.NeedsReview;
        item.Issues = null;
        return true;
    }

    private static void LinkPayer(BillPaymentReconciler.PayerReference? payer, int id)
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
         ImportItemStatus.Invalid or ImportItemStatus.PossibleDuplicate or ImportItemStatus.ReviewedOutsideLedger);

    private static IngestionMovementInput ReadMovement(ImportBatchItem item) =>
        JsonSerializer.Deserialize<IngestionMovementInput>(item.Payload)!;

    private static string FormatAmount(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    private static void CopyBillingForecast(Transaction entry, DateOnly? month, BillingForecastEvidence? evidence, int? version)
    {
        entry.BillingForecastMonth = month;
        entry.BillingForecastEvidence = evidence;
        entry.BillingForecastRuleVersion = version;
    }
}
