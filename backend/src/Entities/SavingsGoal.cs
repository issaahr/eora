namespace HouseholdExpenseManager.Api.Entities;

public sealed class SavingsGoal
{
    public const int NameMaxLength = 100;

    public int Id { get; init; }
    public Guid WorkspaceId { get; init; }
    public string Name { get; set; } = string.Empty;
    public decimal TargetAmount { get; set; }
    public DateOnly TargetDate { get; set; }
    public Guid? CreationKey { get; init; }
    public string? CreationRequestHash { get; init; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public ICollection<SavingsContribution> Contributions { get; } = new List<SavingsContribution>();
}
