using HouseholdExpenseManager.Api.DTOs.Ingestion;

namespace HouseholdExpenseManager.Api.Entities.Ingestion;

internal sealed class ImportBatch
{
    public Guid WorkspaceId { get; init; }
    public Guid Id { get; init; }
    public Guid SourceId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? LastAttemptAt { get; set; }
    public byte[]? SpreadsheetKey { get; set; }
    public List<ImportBatchItem> Items { get; init; } = [];
}

internal sealed class ImportBatchItem
{
    public Guid WorkspaceId { get; init; }
    public Guid BatchId { get; init; }
    public int Number { get; init; }
    public required string Payload { get; init; }
    public ImportItemStatus Status { get; set; }
    public int Attempts { get; set; }
    public ImportItemReason? Reason { get; set; }
    public string? Issues { get; set; }
    public int? TransactionId { get; set; }
}
