using HouseholdExpenseManager.Api.Enums;

namespace HouseholdExpenseManager.Api.Data.Ingestion;

internal sealed class IngestionSource
{
    public Guid Id { get; init; }
    public Guid WorkspaceId { get; init; }
    public IngestionSourceKind Kind { get; init; }
}
