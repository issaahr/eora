using Npgsql;
using Eora.Api.DTOs.Ingestion;
using Eora.Api.Entities;
using Eora.Api.Entities.Ingestion;
using Eora.Api.Enums;
using Eora.Api.Rules;
using Eora.Api.Exceptions;
using Eora.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Eora.Api.Data.Ingestion;

internal sealed class EfImportStore(AppDbContext context) : IImportStore
{
    private const int BatchPageSize = 50;

    // Cada leitura bancária vincula suas transações à autorização que a iniciou.
    internal Func<CancellationToken, Task>? VerifyBankReadAsync { private get; set; }

    public Guid WorkspaceId => context.WorkspaceId;

    public async Task InTransactionAsync(Func<Task> action, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await context.LockWorkspaceAsync(cancellationToken);
            if (VerifyBankReadAsync is not null) await VerifyBankReadAsync(cancellationToken);
            await action();
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            throw new ImportWriteException(exception, exception is DbUpdateConcurrencyException ||
                exception.InnerException is PostgresException
                {
                    SqlState: PostgresErrorCodes.UniqueViolation,
                    ConstraintName: "IX_PluggyConnections_WorkspaceId_InstitutionKey" or "PK_PluggyConnections"
                });
        }
        finally
        {
            context.ChangeTracker.Clear();
        }
    }

    public Task SaveAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
    public void Add(ImportBatch batch) => context.ImportBatches.Add(batch);
    public void Add(Transaction transaction) => context.Transactions.Add(transaction);
    public void Add(CardMonthDecision decision) => context.CardMonthDecisions.Add(decision);

    public async Task<ImportBatch> GetBatchAsync(Guid id, CancellationToken cancellationToken) =>
        await context.ImportBatches.AsNoTracking().Include(batch => batch.Items)
            .SingleOrDefaultAsync(batch => batch.WorkspaceId == WorkspaceId && batch.Id == id, cancellationToken)
        ?? throw new NotFoundException("Lote de importação não encontrado.");

    public Task CloseDuplicateReviewAsync(long order, int number, CancellationToken cancellationToken) =>
        context.ImportBatchItems.Where(item => item.WorkspaceId == WorkspaceId && item.Batch.ObservationOrder == order &&
                item.Number == number && item.Status == ImportItemStatus.PossibleDuplicate)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.Status, ImportItemStatus.ReviewedOutsideLedger)
                .SetProperty(item => item.Reason, ImportItemReason.SourceChangeSuperseded), cancellationToken);

    public async Task<IReadOnlyDictionary<(string Account, string Movement), ImportReviewSnapshot>> ReadReviewSnapshotsAsync(
        Guid sourceId, IngestionMovementInput[] movements, CancellationToken cancellationToken)
    {
        var keys = movements.Select(m => (m.ExternalAccountRef, m.ExternalMovementRef)).ToHashSet();
        var result = new Dictionary<(string, string), ImportReviewSnapshot>();
        if (keys.Count == 0) return result;
        var accounts = keys.Select(k => k.ExternalAccountRef).Distinct().ToArray();
        var ids = keys.Select(k => k.ExternalMovementRef).Distinct().ToArray();
        var query = from reference in context.IngestionMovementReferences.AsNoTracking()
            where reference.WorkspaceId == WorkspaceId && reference.SourceId == sourceId &&
                accounts.Contains(reference.ExternalAccountRef) && ids.Contains(reference.ExternalMovementRef)
            join visible in context.PersonalTransactions.AsNoTracking() on reference.TransactionId equals (int?)visible.Id into entries
            from entry in entries.DefaultIfEmpty()
            select new ImportReviewSnapshot(reference, entry, context.ImportBatches
                .Where(batch => batch.WorkspaceId == WorkspaceId && batch.ObservationOrder == reference.LastObservedBatchOrder)
                .Select(batch => (Guid?)batch.Id).FirstOrDefault());
        foreach (var row in await query.ToListAsync(cancellationToken))
        {
            var key = (row.Reference.ExternalAccountRef, row.Reference.ExternalMovementRef);
            if (keys.Contains(key)) result.Add(key, row);
        }
        return result;
    }

    public Task<Guid?> FindSpreadsheetAsync(byte[] key, CancellationToken cancellationToken) =>
        context.ImportBatches.Where(batch => batch.WorkspaceId == WorkspaceId && batch.SpreadsheetKey == key)
            .Select(batch => (Guid?)batch.Id).SingleOrDefaultAsync(cancellationToken);

    public Task SetSpreadsheetKeyAsync(Guid id, byte[] key, CancellationToken cancellationToken) =>
        context.ImportBatches.Where(batch => batch.WorkspaceId == WorkspaceId && batch.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(batch => batch.SpreadsheetKey, key), cancellationToken);

    public async Task<IReadOnlyList<IngestionAccountBinding>> ListAccountKindsAsync(int[] ids, CancellationToken cancellationToken) =>
        await context.IngestionAccountLinks.Where(link => link.WorkspaceId == WorkspaceId && ids.Contains(link.AccountId) &&
                link.Kind != IngestionAccountKind.Unclassified)
            .Select(link => new { link.AccountId, link.Kind })
            .Union(context.PersonalAccounts.Where(account => ids.Contains(account.Id) && account.Kind != IngestionAccountKind.Unclassified)
                .Select(account => new { AccountId = account.Id, account.Kind }))
            .Select(account => new IngestionAccountBinding(account.AccountId, account.Kind)).ToArrayAsync(cancellationToken);

    public async Task<ImportBatchItem> GetItemAsync(Guid batchId, int number, CancellationToken cancellationToken) =>
        await context.ImportBatchItems.Include(item => item.Batch).SingleOrDefaultAsync(item =>
            item.WorkspaceId == WorkspaceId && item.BatchId == batchId && item.Number == number, cancellationToken)
        ?? throw new NotFoundException("Item de importação não encontrado.");

    public async Task MarkAttemptAsync(Guid batchId, DateTimeOffset time, CancellationToken cancellationToken)
    {
        await context.ImportBatches.Where(batch => batch.WorkspaceId == WorkspaceId && batch.Id == batchId &&
                (batch.LastAttemptAt == null || batch.LastAttemptAt < time))
            .ExecuteUpdateAsync(update => update.SetProperty(batch => batch.LastAttemptAt, time), cancellationToken);
    }

    public async Task<ImportBatchPage> ListAsync(int page, CancellationToken cancellationToken)
    {
        if (page - 1 > int.MaxValue / BatchPageSize)
        {
            return new(page, [], false);
        }
        var batches = await context.ImportBatches.Where(batch => batch.WorkspaceId == WorkspaceId)
            .OrderByDescending(batch => batch.CreatedAt).ThenByDescending(batch => batch.Id)
            .Skip((page - 1) * BatchPageSize).Take(BatchPageSize + 1)
            .Select(batch => new ImportBatchSummary(batch.Id, batch.CreatedAt, batch.LastAttemptAt, batch.Items.Count,
                batch.Items.Count(item => item.Status == ImportItemStatus.Imported || item.Status == ImportItemStatus.AlreadyImported),
                batch.Items.Count(item => item.Status == ImportItemStatus.Pending),
                batch.Items.Count(item => item.Status == ImportItemStatus.PossibleDuplicate ||
                    item.Status == ImportItemStatus.NeedsReview || item.Status == ImportItemStatus.Provisional),
                batch.Items.Count(item => item.Status == ImportItemStatus.Failed || item.Status == ImportItemStatus.Invalid)))
            .ToListAsync(cancellationToken);
        bool hasNext = batches.Count > BatchPageSize;
        if (hasNext)
        {
            batches.RemoveAt(BatchPageSize);
        }
        return new(page, batches, hasNext);
    }

    public Task<IngestionMovementReference> GetReferenceAsync(IngestionMovementInput movement, CancellationToken cancellationToken) =>
        context.IngestionMovementReferences.SingleAsync(reference =>
            reference.WorkspaceId == WorkspaceId && reference.SourceId == movement.SourceRef &&
            reference.ExternalAccountRef == movement.ExternalAccountRef &&
            reference.ExternalMovementRef == movement.ExternalMovementRef, cancellationToken);

    public Task<bool> HasDescriptionEditAsync(int id, CancellationToken cancellationToken) =>
        context.IngestionMovementReferences.AnyAsync(r => r.WorkspaceId == WorkspaceId && r.TransactionId == id &&
            r.EditedSourceDescription != null, cancellationToken);

    public Task<bool> IsStrickenAsync(int id, CancellationToken cancellationToken) =>
        context.WorkspaceTransactions.AnyAsync(t => t.Id == id && t.IsStricken, cancellationToken);

    public Task<Transaction?> FindTransactionAsync(int id, CancellationToken cancellationToken) =>
        context.PersonalTransactions.SingleOrDefaultAsync(entry => entry.Id == id, cancellationToken);

    public Task MarkProvisionalItemsReviewedAsync(int transactionId, CancellationToken cancellationToken) =>
        context.ImportBatchItems.Where(item => item.WorkspaceId == WorkspaceId && item.TransactionId == transactionId &&
                item.Status == ImportItemStatus.Provisional)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.Status, ImportItemStatus.AlreadyImported),
                cancellationToken);

    public Task<int?> FindCategoryAsync(string normalizedName, CancellationToken cancellationToken) =>
        context.PersonalCategories.Where(category => category.NormalizedName == normalizedName)
            .Select(category => (int?)category.Id).SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<int?>> FindManualCategoryChoicesAsync(
        string description, int limit, CancellationToken cancellationToken)
    {
        string normalized = description.Trim().ToUpperInvariant();
        return await context.PersonalTransactions
            .Where(entry => entry.AccountId != null && entry.Type == TransactionType.Expense &&
                entry.CategoryManuallySet && entry.Description.Trim().ToUpper() == normalized)
            .Select(entry => entry.CategoryId).Distinct().Take(limit).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Transaction>> FindMatchesAsync(
        Guid sourceId, Guid batchId, Transaction proposed, CancellationToken cancellationToken,
        int afterId = 0, int? selectedId = null)
    {
        Guid workspaceId = WorkspaceId;
        bool bankConnection = await context.IngestionSources.AnyAsync(source =>
            source.WorkspaceId == workspaceId && source.Id == sourceId && source.Kind == IngestionSourceKind.BankConnection,
            cancellationToken);
        string normalizedDescription = proposed.Description.Trim().ToUpperInvariant();
        var sourceLinks = context.IngestionMovementReferences.Where(r => r.WorkspaceId == workspaceId && r.SourceId == sourceId);
        var candidates = from entry in context.WorkspaceTransactions.AsNoTracking()
            where entry.AccountId == proposed.AccountId && entry.DestinationAccountId == proposed.DestinationAccountId &&
                entry.Type == proposed.Type
            let sameSourceCandidate = bankConnection && entry.Amount == proposed.Amount && !context.ImportBatchItems.Any(i => i.WorkspaceId == workspaceId &&
                i.BatchId == batchId && i.TransactionId == entry.Id)
            let matchesLedger = entry.Amount == proposed.Amount &&
                (proposed.BillingDueDate != null && entry.BillingDueDate == proposed.BillingDueDate ||
                    (entry.BillingDueDate == null || proposed.BillingDueDate == null) && entry.TransactionDate == proposed.TransactionDate)
            let matchesReviewedSource = entry.BillingDueDate == proposed.BillingDueDate &&
                context.IngestionMovementReferences.Any(r => r.WorkspaceId == workspaceId && r.TransactionId == entry.Id && r.ReviewedSourceAmount == proposed.Amount && r.ReviewedSourceDate == proposed.TransactionDate &&
                    (r.EditedSourceDescription ?? entry.Description).Trim().ToUpper() == normalizedDescription)
            where (matchesLedger || matchesReviewedSource && (!bankConnection || entry.Amount == proposed.Amount)) &&
                !sourceLinks.Any(r => r.TransactionId == entry.Id) || sameSourceCandidate &&
                (matchesLedger && entry.Description.Trim().ToUpper() == normalizedDescription || matchesReviewedSource)
            orderby entry.Id
            select entry;
        return await candidates.Where(entry => entry.Id > afterId && (selectedId == null || entry.Id == selectedId))
            .Take(ImportBatchRules.MatchPageSize + 1).ToListAsync(cancellationToken);
    }

    public async Task<bool> HasBillCoverageAsync(IngestionMovementInput movement, int cardAccountId,
        IngestionBillPaymentInput bill, CancellationToken cancellationToken)
    {
        var covered = await (from reference in context.IngestionMovementReferences
            join entry in context.PersonalTransactions on reference.TransactionId equals (int?)entry.Id
            where reference.WorkspaceId == WorkspaceId && reference.SourceId == movement.SourceRef &&
                  reference.ExternalAccountRef == movement.ExternalAccountRef &&
                  bill.ChargeReferences.Contains(reference.ExternalMovementRef) &&
                  entry.AccountId == cardAccountId && entry.Type == TransactionType.Expense &&
                  entry.BillingDueDate == bill.BillingDueDate
            select new { entry.Id, entry.Amount }).Distinct().ToListAsync(cancellationToken);
        return covered.Count == bill.ChargeReferences.Count && covered.Sum(entry => entry.Amount) == movement.Amount;
    }
}
