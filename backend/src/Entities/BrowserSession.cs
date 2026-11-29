namespace HouseholdExpenseManager.Api.Entities;

/// <summary>Sessão revogável de um navegador, identificada pelo hash de um token aleatório.</summary>
public sealed class BrowserSession
{
    public required string TokenHash { get; init; }
    public Guid UserId { get; init; }
    public EoraUser User { get; init; } = null!;
    public DateTimeOffset ExpiresAt { get; init; }
}
