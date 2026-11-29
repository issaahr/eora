namespace HouseholdExpenseManager.Api.Security;

/// <summary>Espaço financeiro resolvido para a operação atual.</summary>
public sealed record WorkspaceScope(Func<Guid?> resolveId)
{
    public const string Claim = "eora_workspace";

    public Guid RequireId() => resolveId() ?? throw new InvalidOperationException("A operação exige um espaço pessoal.");
}
