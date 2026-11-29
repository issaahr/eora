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
    /// <param name="idempotencyKey">Chave UUID opcional. Reutilize para repetir o mesmo lançamento após falha de comunicação.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>A despesa registrada com os dados da conta.</returns>
    /// <exception cref="NotFoundException">A conta informada não existe.</exception>
    Task<AccountTransactionResponse> CreateManualExpenseAsync(
        ManualTransactionRequest request,
        CancellationToken cancellationToken, Guid? idempotencyKey = null);

    /// <summary>
    /// Atualiza os dados de uma despesa manual vinculada a uma conta.
    /// </summary>
    /// <param name="id">Identificador interno da despesa.</param>
    /// <param name="request">Conta, descrição, valor em BRL e data da movimentação.</param>
    /// <param name="version">Versão esperada do lançamento.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>A despesa atualizada.</returns>
    /// <exception cref="NotFoundException">A despesa manual ou a conta informada não existe.</exception>
    Task<AccountTransactionResponse> UpdateManualExpenseAsync(
        int id,
        ManualTransactionRequest request,
        CancellationToken cancellationToken, uint? version = null);

    /// <summary>
    /// Exclui uma despesa manual do histórico.
    /// </summary>
    /// <param name="id">Identificador interno da despesa.</param>
    /// <param name="version">Versão esperada do lançamento.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <exception cref="NotFoundException">A despesa manual não existe.</exception>
    Task DeleteManualExpenseAsync(int id, CancellationToken cancellationToken, uint? version = null);

    /// <summary>
    /// Registra uma receita manual vinculada a uma conta.
    /// </summary>
    /// <param name="request">Conta, descrição, valor em BRL e data da movimentação.</param>
    /// <param name="idempotencyKey">Chave UUID opcional. Reutilize para repetir o mesmo lançamento após falha de comunicação.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>A receita registrada com os dados da conta.</returns>
    /// <exception cref="NotFoundException">A conta informada não existe.</exception>
    Task<AccountTransactionResponse> CreateManualIncomeAsync(
        ManualTransactionRequest request,
        CancellationToken cancellationToken, Guid? idempotencyKey = null);

    /// <summary>
    /// Atualiza os dados de uma receita manual vinculada a uma conta.
    /// </summary>
    /// <param name="id">Identificador interno da receita.</param>
    /// <param name="request">Conta, descrição, valor em BRL e data da movimentação.</param>
    /// <param name="version">Versão esperada do lançamento.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>A receita atualizada.</returns>
    /// <exception cref="NotFoundException">A receita manual ou a conta informada não existe.</exception>
    Task<AccountTransactionResponse> UpdateManualIncomeAsync(
        int id,
        ManualTransactionRequest request,
        CancellationToken cancellationToken, uint? version = null);

    /// <summary>
    /// Exclui uma receita manual do histórico.
    /// </summary>
    /// <param name="id">Identificador interno da receita.</param>
    /// <param name="version">Versão esperada do lançamento.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <exception cref="NotFoundException">A receita manual não existe.</exception>
    Task DeleteManualIncomeAsync(int id, CancellationToken cancellationToken, uint? version = null);

    /// <summary>
    /// Registra uma transferência manual entre duas contas distintas.
    /// </summary>
    /// <param name="request">Origem, destino, descrição, valor e data.</param>
    /// <param name="idempotencyKey">Chave UUID opcional. Reutilize para repetir o mesmo lançamento após falha de comunicação.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>A transferência registrada.</returns>
    Task<AccountTransactionResponse> CreateManualTransferAsync(
        ManualTransferRequest request,
        CancellationToken cancellationToken, Guid? idempotencyKey = null);

    /// <summary>
    /// Atualiza uma transferência manual e suas contas.
    /// </summary>
    /// <param name="id">Identificador da transferência.</param>
    /// <param name="request">Novos dados da origem, destino, descrição, valor e data.</param>
    /// <param name="version">Versão esperada do lançamento.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>A transferência atualizada.</returns>
    Task<AccountTransactionResponse> UpdateManualTransferAsync(
        int id,
        ManualTransferRequest request,
        CancellationToken cancellationToken, uint? version = null);

    /// <summary>
    /// Exclui a transferência manual do histórico das duas contas.
    /// </summary>
    /// <param name="id">Identificador da transferência.</param>
    /// <param name="version">Versão esperada do lançamento.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    Task DeleteManualTransferAsync(int id, CancellationToken cancellationToken, uint? version = null);

    /// <summary>
    /// Registra a escolha manual de categoria de um lançamento vinculado a uma conta.
    /// </summary>
    /// <param name="id">Identificador interno do lançamento.</param>
    /// <param name="request">Identificador da categoria ou nulo para limpar o vínculo.</param>
    /// <param name="version">Versão esperada do lançamento.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>A classificação efetiva do lançamento e a indicação de escolha manual.</returns>
    /// <exception cref="NotFoundException">O lançamento ou a categoria informada não existe.</exception>
    Task<TransactionCategoryResponse> SetCategoryAsync(
        int id,
        SetTransactionCategoryRequest request,
        CancellationToken cancellationToken, uint? version = null);

    /// <summary>
    /// Consolida receitas, despesas e gastos por categoria e compara com o mês anterior.
    /// </summary>
    /// <param name="month">Primeiro dia do mês de referência.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da consulta.</param>
    /// <returns>Totais de todas as contas, despesas por categoria interna e comparação quando disponível.</returns>
    Task<MonthlyInsightsResponse> GetMonthlyInsightsAsync(
        DateOnly month,
        CancellationToken cancellationToken);

    /// <summary>
    /// Consulta uma página do histórico mensal com totais do conjunto filtrado.
    /// </summary>
    /// <param name="query">Mês, paginação e filtros opcionais de conta, tipo e categoria.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da consulta.</param>
    /// <returns>Página ordenada por data e identificador, com os totais do conjunto filtrado.</returns>
    Task<MonthlyHistoryResponse> GetPagedHistoryAsync(
        HistoryQuery query,
        CancellationToken cancellationToken);

    /// <summary>
    /// Consulta os lançamentos por conta no mês da movimentação.
    /// </summary>
    /// <param name="month">Data que identifica o mês a consultar.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da consulta.</param>
    /// <param name="query">Página e tamanho da lista.</param>
    /// <returns>Uma página do mês em ordem decrescente de data ou uma lista vazia.</returns>
    Task<IReadOnlyList<AccountTransactionResponse>> GetHistoryAsync(
        DateOnly month,
        CancellationToken cancellationToken, TransactionPageQuery? query = null);

    /// <summary>
    /// Cria uma nova transação.
    /// </summary>
    Task<TransactionResponse> CreateAsync(CreateTransactionRequest request);

    /// <summary>
    /// Consulta uma página de transações legadas.
    /// </summary>
    /// <param name="query">Página e tamanho da lista.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da consulta.</param>
    /// <returns>Transações da página em ordem decrescente de criação.</returns>
    Task<IReadOnlyList<TransactionResponse>> GetAllAsync(
        TransactionPageQuery? query = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Consulta uma página de transações legadas de uma pessoa.
    /// </summary>
    /// <param name="personId">Identificador da pessoa.</param>
    /// <param name="query">Página e tamanho da lista.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da consulta.</param>
    /// <returns>Transações da pessoa na página em ordem decrescente de criação.</returns>
    Task<IReadOnlyList<TransactionResponse>> GetByPersonAsync(
        int personId, TransactionPageQuery? query = null, CancellationToken cancellationToken = default);
}
