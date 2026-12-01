namespace HouseholdExpenseManager.Api.Entities;

public sealed class SavingsContribution
{
    public Guid WorkspaceId { get; init; }
    public int GoalId { get; init; }
    public Guid Id { get; init; }
    public decimal Amount { get; set; }
    public int? TransferId { get; set; }
    public Transaction? Transfer { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? CancelledAt { get; set; }
}
