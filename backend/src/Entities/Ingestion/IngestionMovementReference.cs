using Eora.Api.DTOs.Ingestion;

namespace Eora.Api.Entities.Ingestion;

internal sealed class IngestionMovementReference
{
    public Guid WorkspaceId { get; init; }
    public Guid SourceId { get; init; }
    public required string ExternalAccountRef { get; init; }
    public required string ExternalMovementRef { get; init; }
    public int? TransactionId { get; set; }
    public string? AppliedFingerprint { get; set; }
    public string? EditedSourceDescription { get; set; }
    public decimal? ReviewedSourceAmount { get; set; }
    public DateOnly? ReviewedSourceDate { get; set; }
    public CardOperationDecision? ReviewedOperation { get; set; }
    public DateTimeOffset? OperationReviewedAt { get; set; }
    public long LastObservedBatchOrder { get; set; }
    public int LastObservedItemNumber { get; set; }
}
