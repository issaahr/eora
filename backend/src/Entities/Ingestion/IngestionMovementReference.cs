using HouseholdExpenseManager.Api.DTOs.Ingestion;

namespace HouseholdExpenseManager.Api.Entities.Ingestion;

internal sealed class IngestionMovementReference
{
    public Guid WorkspaceId { get; init; }
    public Guid SourceId { get; init; }
    public required string ExternalAccountRef { get; init; }
    public required string ExternalMovementRef { get; init; }
    public int? TransactionId { get; set; }
    public string? AppliedFingerprint { get; set; }
    public CardOperationDecision? ReviewedOperation { get; set; }
    public DateTimeOffset? OperationReviewedAt { get; set; }
    public long LastObservedBatchOrder { get; set; }
    public int LastObservedItemNumber { get; set; }
}
