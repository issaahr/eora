namespace HouseholdExpenseManager.Api.Entities;

/// <summary>Fronteira dos dados financeiros pessoais.</summary>
public sealed class PersonalWorkspace
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid UserId { get; init; }
}
