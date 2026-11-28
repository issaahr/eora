using HouseholdExpenseManager.Api.DTOs.Transaction.Request;
using HouseholdExpenseManager.Api.DTOs.Transaction.Response;
using HouseholdExpenseManager.Api.Exceptions;

namespace HouseholdExpenseManager.Api.Services.Interfaces;

/// <summary>
/// Define os casos de uso relacionados ao cadastro de transações.
/// </summary>
public interface ITransactionService
{
    /// <summary>
    /// Registra uma despesa manual vinculada a uma conta.
    /// </summary>
    /// <param name="request">Conta, descrição, valor em BRL e data da movimentação.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>A despesa registrada com os dados da conta.</returns>
    /// <exception cref="NotFoundException">A conta informada não existe.</exception>
    Task<AccountTransactionResponse> CreateManualExpenseAsync(
        ManualExpenseRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Atualiza os dados de uma despesa manual vinculada a uma conta.
    /// </summary>
    /// <param name="id">Identificador interno da despesa.</param>
    /// <param name="request">Conta, descrição, valor em BRL e data da movimentação.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>A despesa atualizada.</returns>
    /// <exception cref="NotFoundException">A despesa manual ou a conta informada não existe.</exception>
    Task<AccountTransactionResponse> UpdateManualExpenseAsync(
        int id,
        ManualExpenseRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Exclui uma despesa manual do histórico.
    /// </summary>
    /// <param name="id">Identificador interno da despesa.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <exception cref="NotFoundException">A despesa manual não existe.</exception>
    Task DeleteManualExpenseAsync(int id, CancellationToken cancellationToken);

    /// <summary>
    /// Consulta os lançamentos por conta no mês da movimentação.
    /// </summary>
    /// <param name="month">Data que identifica o mês a consultar.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da consulta.</param>
    /// <returns>Lançamentos do mês em ordem decrescente de data ou uma lista vazia.</returns>
    Task<IReadOnlyList<AccountTransactionResponse>> GetHistoryAsync(
        DateOnly month,
        CancellationToken cancellationToken);

    /// <summary>
    /// Cria uma nova transação.
    /// </summary>
    Task<TransactionResponse> CreateAsync(CreateTransactionRequest request);

    /// <summary>
    /// Lista todas as transações cadastradas.
    /// </summary>
    Task<IReadOnlyList<TransactionResponse>> GetAllAsync();


    /// <summary>
    /// Lista todas as transações de uma pessoa.
    /// </summary>
    Task<IReadOnlyList<TransactionResponse>> GetByPersonAsync(int personId);
}
