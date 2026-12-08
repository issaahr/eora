using Eora.Api.DTOs.Transaction.Request;
using Eora.Api.DTOs.Transaction.Response;

namespace Eora.Api.Services.Interfaces;

/// <summary>Consulta o Livro-caixa e os agregados mensais do espaço pessoal.</summary>
public interface ILedgerReadService
{
    /// <summary>Lista os meses com lançamentos ativos pela competência usada no Livro-caixa.</summary>
    /// <param name="year">Ano-calendário consultado.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da consulta.</param>
    /// <returns>Meses distintos em ordem crescente.</returns>
    Task<int[]> GetLedgerMonthsAsync(int year, CancellationToken cancellationToken);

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
}
