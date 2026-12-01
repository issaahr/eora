namespace HouseholdExpenseManager.Api.Security;

/// <summary>Espaço financeiro resolvido para a operação atual.</summary>
public sealed record WorkspaceScope(Func<Guid?> resolveId)
{
    public const string Claim = "eora_workspace";
    private Guid? connectionWorkspace;

    /// <summary>Retorna o espaço da conexão autorizada ou da sessão autenticada.</summary>
    /// <returns>Identificador interno do espaço.</returns>
    public Guid RequireId() => connectionWorkspace ?? resolveId()
        ?? throw new InvalidOperationException("A operação exige um espaço pessoal.");

    internal void SetBackgroundWorkspace(Guid workspaceId)
    {
        if (resolveId() is not null || connectionWorkspace is not null || workspaceId == Guid.Empty)
        {
            throw new InvalidOperationException("A conexão exige um novo escopo de execução.");
        }
        connectionWorkspace = workspaceId;
    }
}
