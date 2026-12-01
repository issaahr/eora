using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Enums;

namespace HouseholdExpenseManager.Api.Services.Interfaces;

/// <summary>Registra e resolve referências de ingestão no espaço pessoal autorizado para a operação.</summary>
public interface IIngestionReferenceStore
{
    /// <summary>Cria a origem interna de uma conexão bancária ou de um lote.</summary>
    /// <param name="kind">Tipo interno da origem.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>Identificador interno gerado para a origem.</returns>
    Task<Guid> CreateSourceAsync(IngestionSourceKind kind, CancellationToken cancellationToken);

    /// <summary>Verifica se a origem pertence ao espaço pessoal autorizado.</summary>
    /// <param name="sourceId">Identificador interno da origem.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>Verdadeiro quando a origem está disponível no espaço atual.</returns>
    Task<bool> SourceExistsAsync(Guid sourceId, CancellationToken cancellationToken);

    /// <summary>Vincula uma conta externa a uma conta interna do mesmo espaço.</summary>
    /// <param name="sourceId">Identificador interno da origem.</param>
    /// <param name="externalAccountRef">Referência opaca da conta na origem.</param>
    /// <param name="accountId">Identificador da conta interna.</param>
    /// <param name="accountKind">Tipo interno conhecido da conta no vínculo.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>Tarefa que termina após persistir ou reconhecer o mesmo vínculo.</returns>
    Task BindAccountAsync(
        Guid sourceId, string externalAccountRef, int accountId, IngestionAccountKind accountKind,
        CancellationToken cancellationToken);

    /// <summary>Resolve a conta interna de um vínculo no espaço autorizado.</summary>
    /// <param name="sourceId">Identificador interno da origem.</param>
    /// <param name="externalAccountRef">Referência opaca da conta na origem.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>Conta interna e tipo do vínculo ou nulo quando o vínculo não está disponível.</returns>
    Task<IngestionAccountBinding?> ResolveAccountAsync(
        Guid sourceId, string externalAccountRef, CancellationToken cancellationToken);

    /// <summary>Registra a identidade do movimento de uma conta externa já vinculada.</summary>
    /// <param name="sourceId">Identificador interno da origem.</param>
    /// <param name="externalAccountRef">Referência opaca da conta na origem.</param>
    /// <param name="externalMovementRef">Referência opaca do movimento na conta da origem.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>Verdadeiro ao registrar uma nova referência e falso ao reconhecer a mesma referência.</returns>
    Task<bool> RegisterMovementReferenceAsync(
        Guid sourceId, string externalAccountRef, string externalMovementRef, CancellationToken cancellationToken);
}
