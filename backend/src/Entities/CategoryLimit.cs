namespace HouseholdExpenseManager.Api.Entities;

/// <summary>Teto mensal recorrente para uma categoria do espaço pessoal.</summary>
public sealed class CategoryLimit
{
    public const int AmountPrecision = 18;
    public const int AmountScale = 2;

    public Guid WorkspaceId { get; init; }
    public int CategoryId { get; init; }
    public Category Category { get; init; } = null!;
    public decimal Amount { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}
