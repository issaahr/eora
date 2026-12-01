using HouseholdExpenseManager.Api.Enums;

namespace HouseholdExpenseManager.Api.Data.Ingestion;

internal sealed class IngestionAccountLink
{
    public Guid WorkspaceId { get; init; }
    public Guid SourceId { get; init; }
    public required string ExternalAccountRef { get; init; }
    public int AccountId { get; init; }
    public IngestionAccountKind Kind { get; set; }
}
