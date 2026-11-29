namespace HouseholdExpenseManager.Api.Entities;

public sealed class Category
{
    public const int NameMaxLength = 150;

    public int Id { get; set; }
    public required string Name { get; set; }
    public required string NormalizedName { get; set; }
}
