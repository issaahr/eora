using HouseholdExpenseManager.Api.Enums;

namespace HouseholdExpenseManager.Api.Entities;

public sealed class Account
{
    public Guid WorkspaceId { get; set; }
    public const int NameMaxLength = 150;

    public int Id { get; set; }
    public required string Name { get; set; }
    public IngestionAccountKind Kind { get; set; } = IngestionAccountKind.Unclassified;
}
