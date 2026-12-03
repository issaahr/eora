using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Entities.Ingestion;
using HouseholdExpenseManager.Api.Enums;

namespace HouseholdExpenseManager.Api.Services.Interfaces;

internal interface IImportStore
{
    Guid WorkspaceId { get; }
    /// <summary>Serializa gravações do espaço em uma transação e libera o rastreamento do EF ao concluir.</summary>
    Task InTransactionAsync(Func<Task> action, CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
    void Add(ImportBatch batch);
    void Add(Transaction transaction);
    void Add(CardMonthDecision decision);
    Task<ImportBatch> GetBatchAsync(Guid id, CancellationToken cancellationToken);
    Task<Guid?> FindBatchByOrderAsync(long order, CancellationToken cancellationToken);
    Task<Guid?> FindSpreadsheetAsync(byte[] key, CancellationToken cancellationToken);
    Task SetSpreadsheetKeyAsync(Guid id, byte[] key, CancellationToken cancellationToken);
    Task<IReadOnlyList<IngestionAccountBinding>> ListAccountKindsAsync(int[] ids, CancellationToken cancellationToken);
    Task<ImportBatchItem> GetItemAsync(Guid batchId, int number, CancellationToken cancellationToken);
    Task MarkAttemptAsync(Guid batchId, DateTimeOffset time, CancellationToken cancellationToken);
    Task<ImportBatchPage> ListAsync(int page, CancellationToken cancellationToken);
    Task<IngestionMovementReference> GetReferenceAsync(IngestionMovementInput movement, CancellationToken cancellationToken);
    Task<Transaction?> FindTransactionAsync(int id, CancellationToken cancellationToken);
    Task MarkProvisionalItemsReviewedAsync(int transactionId, CancellationToken cancellationToken);
    Task<int?> FindCategoryAsync(string normalizedName, CancellationToken cancellationToken);
    Task<IReadOnlyList<int?>> FindManualCategoryChoicesAsync(string description, int limit, CancellationToken cancellationToken);
    Task<IReadOnlyList<Transaction>> FindMatchesAsync(Guid sourceId, Guid batchId, Transaction proposed, CancellationToken cancellationToken);
    Task<bool> HasBillCoverageAsync(IngestionMovementInput movement, int cardAccountId,
        IngestionBillPaymentInput bill, CancellationToken cancellationToken);
}

internal sealed class ImportWriteException(Exception inner, bool isConcurrencyConflict)
    : Exception("Falha ao gravar um item de importação.", inner)
{
    internal bool IsConcurrencyConflict { get; } = isConcurrencyConflict;
}
