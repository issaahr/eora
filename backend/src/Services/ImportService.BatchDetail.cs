using Eora.Api.DTOs.Ingestion;
using Eora.Api.Entities.Ingestion;
using Eora.Api.Exceptions;
using Eora.Api.Rules;

namespace Eora.Api.Services;

internal sealed partial class ImportService
{
    /// <inheritdoc />
    public async Task<ImportBatchDetail> GetAsync(Guid batchId, CancellationToken cancellationToken)
    {
        var batch = await store.GetBatchAsync(batchId, cancellationToken);
        var rows = batch.Items.OrderBy(item => item.Number).Select(item =>
        {
            var movement = ReadMovement(item);
            var issues = ReadIssues(item);
            var choices = OperationChoices(item, movement, issues);
            bool checkOrder = item.Status == ImportItemStatus.PossibleDuplicate ||
                item.Reason is ImportItemReason.SourceChangeSuperseded or ImportItemReason.SourceMovementChanged ||
                choices.Length > 0 || CanConfirmBillingDate(item, movement, issues);
            return (item, movement, issues, choices, checkOrder, reviewMonth: CanReviewBillingMonth(item, movement, issues));
        }).ToArray();
        var snapshots = await store.ReadReviewSnapshotsAsync(batch.SourceId,
            rows.Where(row => row.checkOrder || row.reviewMonth).Select(row => row.movement).ToArray(), cancellationToken);
        List<ImportItemResult> results = [];
        foreach (var (item, movement, issues, choices, checkOrder, reviewMonth) in rows)
        {
            snapshots.TryGetValue((movement.ExternalAccountRef, movement.ExternalMovementRef), out var snapshot);
            var reviewReference = snapshot?.Reference;
            bool superseded = checkOrder && reviewReference is not null && IsSuperseded(item, reviewReference);
            var page = !superseded && item.Status == ImportItemStatus.PossibleDuplicate
                ? await ReadMatchesAsync(item, movement, 0, cancellationToken) : new ImportMatchPage([], false);
            var change = item.Reason == ImportItemReason.SourceMovementChanged && !superseded
                ? await ReadSourceChangeAsync(item, movement, cancellationToken)
                : null;
            Guid? currentBatch = superseded ? snapshot?.LatestBatch : null;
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
                    : null, reviewMonth && !superseded ? ReadBillingMonthReview(item, movement, snapshot) : null,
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
}
