using HouseholdExpenseManager.Api.DTOs.Account.Request;
using HouseholdExpenseManager.Api.DTOs.Account.Response;

namespace HouseholdExpenseManager.Api.Services.Interfaces;

/// <summary>
/// Define as operações de cadastro e consulta de contas manuais.
/// </summary>
public interface IAccountService
{
    /// <summary>
    /// Cadastra uma conta manual.
    /// </summary>
    /// <param name="request">Nome da conta manual.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>A conta criada, com seu identificador interno.</returns>
    Task<AccountResponse> CreateAsync(CreateAccountRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Lista as contas por nome.
    /// </summary>
    /// <param name="cancellationToken">Sinal de cancelamento da consulta.</param>
    /// <returns>Contas ordenadas por nome e, em caso de empate, por identificador.</returns>
    Task<IReadOnlyList<AccountResponse>> GetAllAsync(CancellationToken cancellationToken);
}
