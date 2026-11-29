namespace HouseholdExpenseManager.Api.Entities;

/// <summary>Identidade individual usada para entrar no Eora.</summary>
public sealed class EoraUser
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Username { get; init; }
    public required string NormalizedUsername { get; init; }
    public required string PasswordHash { get; init; }
    public bool IsEnabled { get; set; } = true;
    public PersonalWorkspace Workspace { get; init; } = new();
}
