using System.ComponentModel.DataAnnotations;
using Eora.Api.DTOs.Transaction.Request;
using Eora.Api.DTOs.Transaction.Response;
using Eora.Api.Services.Interfaces;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Eora.Api.Controllers;

/// <summary>
/// Gerencia operações relacionadas às transações.
/// </summary>
[ApiController]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
[Route("api/[controller]")]
public sealed class TransactionController(
    ITransactionService service,
    ILedgerReadService ledger
) : ControllerBase
{
    /// <summary>Corrige um lançamento vinculado a uma importação no espaço autenticado.</summary>
    /// <param name="id">Identificador interno do lançamento.</param>
    /// <param name="request">Descrição, data e valor. O valor bancário é somente para leitura.</param>
    /// <param name="version">Versão consultada no Livro-caixa.</param>
    /// <param name="entries">Serviço de decisões sobre lançamentos importados.</param>
    /// <param name="cancellationToken">Cancelamento da operação.</param>
    /// <returns>Resposta sem conteúdo após aplicar a decisão.</returns>
    [HttpPut("{id:int}/imported")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(400, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(404, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(409, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(413, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(415, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(500, "application/problem+json")]
    public async Task<IActionResult> EditImported(int id, [Required] ImportedEntryEditRequest request,
        [FromHeader(Name = "X-Transaction-Version"), Required] uint? version, [FromServices] IImportedEntryService entries,
        CancellationToken cancellationToken)
    {
        await entries.EditAsync(id, request, version!.Value, cancellationToken);
        return NoContent();
    }

    /// <summary>Risca ou restaura um lançamento vinculado a uma importação no espaço autenticado.</summary>
    /// <param name="id">Identificador interno do lançamento.</param>
    /// <param name="request">Estado de visibilidade desejado.</param>
    /// <param name="version">Versão consultada no Livro-caixa.</param>
    /// <param name="entries">Serviço de decisões sobre lançamentos importados.</param>
    /// <param name="cancellationToken">Cancelamento da operação.</param>
    /// <returns>Resposta sem conteúdo após aplicar a decisão.</returns>
    [HttpPut("{id:int}/stricken")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(400, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(404, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(409, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(413, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(415, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(500, "application/problem+json")]
    public async Task<IActionResult> SetStricken(int id, [Required] ImportedEntryVisibilityRequest request,
        [FromHeader(Name = "X-Transaction-Version"), Required] uint? version, [FromServices] IImportedEntryService entries,
        CancellationToken cancellationToken)
    {
        await entries.SetStrickenAsync(id, request.IsStricken!.Value, version!.Value, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Lança uma despesa manual em uma conta existente.
    /// </summary>
    /// <param name="request">Conta, descrição, valor em BRL e data da movimentação. O valor aceita número ou texto decimal com ponto.</param>
    /// <param name="idempotencyKey">Chave UUID opcional. Reutilize para repetir o mesmo lançamento após falha de comunicação.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>A despesa criada com o identificador e o nome da conta.</returns>
    [HttpPost("manual-expense")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<AccountTransactionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<ActionResult<AccountTransactionResponse>> CreateManualExpense(
        [Required(ErrorMessage = "Informe o corpo da requisição.")] ManualTransactionRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        AccountTransactionResponse response = await service.CreateManualExpenseAsync(request, cancellationToken, idempotencyKey);
        return Created((string?)null, response);
    }

    /// <summary>
    /// Atualiza uma despesa manual e sua data de movimentação.
    /// </summary>
    /// <param name="id">Identificador interno da despesa.</param>
    /// <param name="request">Novos dados da conta, descrição, valor e data. O valor aceita número ou texto decimal com ponto.</param>
    /// <param name="version">Versão do lançamento retornada pela última leitura.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>A despesa atualizada, no mês da nova data.</returns>
    [HttpPut("manual-expense/{id:int}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<AccountTransactionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<ActionResult<AccountTransactionResponse>> UpdateManualExpense(
        int id,
        [Required(ErrorMessage = "Informe o corpo da requisição.")] ManualTransactionRequest request,
        [FromHeader(Name = "X-Transaction-Version"), Required(ErrorMessage = "Informe a versão do lançamento.")] uint? version,
        CancellationToken cancellationToken)
    {
        return Ok(await service.UpdateManualExpenseAsync(id, request, cancellationToken, version!.Value));
    }

    /// <summary>
    /// Exclui uma despesa manual do histórico.
    /// </summary>
    /// <param name="id">Identificador interno da despesa.</param>
    /// <param name="version">Versão do lançamento retornada pela última leitura.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Resposta sem conteúdo após a exclusão.</returns>
    [HttpDelete("manual-expense/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<IActionResult> DeleteManualExpense(int id, [FromHeader(Name = "X-Transaction-Version"), Required(ErrorMessage = "Informe a versão do lançamento.")] uint? version,
        CancellationToken cancellationToken)
    {
        await service.DeleteManualExpenseAsync(id, cancellationToken, version!.Value);
        return NoContent();
    }

    /// <summary>
    /// Lança uma receita manual em uma conta existente.
    /// </summary>
    /// <param name="request">Conta, descrição, valor em BRL e data da movimentação. O valor aceita número ou texto decimal com ponto.</param>
    /// <param name="idempotencyKey">Chave UUID opcional. Reutilize para repetir o mesmo lançamento após falha de comunicação.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>A receita criada com o identificador e o nome da conta.</returns>
    [HttpPost("manual-income")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<AccountTransactionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<ActionResult<AccountTransactionResponse>> CreateManualIncome(
        [Required(ErrorMessage = "Informe o corpo da requisição.")] ManualTransactionRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        AccountTransactionResponse response = await service.CreateManualIncomeAsync(request, cancellationToken, idempotencyKey);
        return Created((string?)null, response);
    }

    /// <summary>
    /// Atualiza uma receita manual e sua data de movimentação.
    /// </summary>
    /// <param name="id">Identificador interno da receita.</param>
    /// <param name="request">Novos dados da conta, descrição, valor e data. O valor aceita número ou texto decimal com ponto.</param>
    /// <param name="version">Versão do lançamento retornada pela última leitura.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>A receita atualizada, no mês da nova data.</returns>
    [HttpPut("manual-income/{id:int}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<AccountTransactionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<ActionResult<AccountTransactionResponse>> UpdateManualIncome(
        int id,
        [Required(ErrorMessage = "Informe o corpo da requisição.")] ManualTransactionRequest request,
        [FromHeader(Name = "X-Transaction-Version"), Required(ErrorMessage = "Informe a versão do lançamento.")] uint? version,
        CancellationToken cancellationToken)
    {
        return Ok(await service.UpdateManualIncomeAsync(id, request, cancellationToken, version!.Value));
    }

    /// <summary>
    /// Exclui uma receita manual do histórico.
    /// </summary>
    /// <param name="id">Identificador interno da receita.</param>
    /// <param name="version">Versão do lançamento retornada pela última leitura.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Resposta sem conteúdo após a exclusão.</returns>
    [HttpDelete("manual-income/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<IActionResult> DeleteManualIncome(int id, [FromHeader(Name = "X-Transaction-Version"), Required(ErrorMessage = "Informe a versão do lançamento.")] uint? version,
        CancellationToken cancellationToken)
    {
        await service.DeleteManualIncomeAsync(id, cancellationToken, version!.Value);
        return NoContent();
    }

    /// <summary>
    /// Registra uma transferência entre duas contas próprias.
    /// </summary>
    /// <param name="request">Origem, destino, descrição, valor em BRL e data da movimentação.</param>
    /// <param name="idempotencyKey">Chave UUID opcional. Reutilize para repetir o mesmo lançamento após falha de comunicação.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>A transferência registrada no histórico das duas contas.</returns>
    [HttpPost("manual-transfer")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<AccountTransactionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<ActionResult<AccountTransactionResponse>> CreateManualTransfer(
        [Required(ErrorMessage = "Informe o corpo da requisição.")] ManualTransferRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        AccountTransactionResponse response = await service.CreateManualTransferAsync(request, cancellationToken, idempotencyKey);
        return Created((string?)null, response);
    }

    /// <summary>
    /// Atualiza uma transferência manual entre contas próprias.
    /// </summary>
    /// <param name="id">Identificador da transferência.</param>
    /// <param name="request">Novos dados da origem, destino, descrição, valor e data.</param>
    /// <param name="version">Versão do lançamento retornada pela última leitura.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>A transferência atualizada.</returns>
    [HttpPut("manual-transfer/{id:int}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<AccountTransactionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<ActionResult<AccountTransactionResponse>> UpdateManualTransfer(
        int id,
        [Required(ErrorMessage = "Informe o corpo da requisição.")] ManualTransferRequest request,
        [FromHeader(Name = "X-Transaction-Version"), Required(ErrorMessage = "Informe a versão do lançamento.")] uint? version,
        CancellationToken cancellationToken)
    {
        return Ok(await service.UpdateManualTransferAsync(id, request, cancellationToken, version!.Value));
    }

    /// <summary>
    /// Remove uma transferência manual do histórico de ambas as contas.
    /// </summary>
    /// <param name="id">Identificador da transferência.</param>
    /// <param name="version">Versão do lançamento retornada pela última leitura.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Resposta sem conteúdo após a exclusão.</returns>
    [HttpDelete("manual-transfer/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<IActionResult> DeleteManualTransfer(int id, [FromHeader(Name = "X-Transaction-Version"), Required(ErrorMessage = "Informe a versão do lançamento.")] uint? version,
        CancellationToken cancellationToken)
    {
        await service.DeleteManualTransferAsync(id, cancellationToken, version!.Value);
        return NoContent();
    }

    /// <summary>
    /// Atribui, troca ou limpa a categoria de um lançamento do Livro-caixa e registra a decisão manual.
    /// </summary>
    /// <param name="id">Identificador interno do lançamento.</param>
    /// <param name="request">Identificador interno da categoria ou nulo para limpar o vínculo.</param>
    /// <param name="version">Versão do lançamento retornada pela última leitura.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>O identificador do lançamento, a categoria efetiva e a indicação de decisão manual.</returns>
    [HttpPut("{id:int}/category")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<TransactionCategoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<ActionResult<TransactionCategoryResponse>> SetCategory(
        int id,
        [Required(ErrorMessage = "Informe o corpo da requisição.")] SetTransactionCategoryRequest request,
        [FromHeader(Name = "X-Transaction-Version"), Required(ErrorMessage = "Informe a versão do lançamento.")] uint? version,
        CancellationToken cancellationToken)
    {
        return Ok(await service.SetCategoryAsync(id, request, cancellationToken, version!.Value));
    }

    /// <summary>Lista os meses do ano com lançamentos ativos no Livro-caixa pessoal.</summary>
    /// <param name="year">Ano-calendário a consultar.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da consulta.</param>
    /// <returns>Números dos meses com movimento, em ordem crescente.</returns>
    [HttpGet("history/months")]
    [ProducesResponseType<int[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<ActionResult<int[]>> GetLedgerMonths(
        [FromQuery, BindRequired, Range(1, 9999)] int year, CancellationToken cancellationToken)
        => Ok(await ledger.GetLedgerMonthsAsync(year, cancellationToken));

    /// <summary>
    /// Consolida o Livro-caixa de todas as contas e compara gastos por categoria com o mês anterior.
    /// </summary>
    /// <param name="month" example="2026-10-01">Primeiro dia do mês, no formato AAAA-MM-01.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Totais e gastos por categoria, com comparação quando os dois meses têm receitas ou despesas.</returns>
    [HttpGet("history/insights")]
    [ProducesResponseType<MonthlyInsightsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<ActionResult<MonthlyInsightsResponse>> GetMonthlyInsights(
        [FromQuery, BindRequired] DateOnly month,
        CancellationToken cancellationToken)
    {
        if (month.Day != 1)
        {
            ModelState.AddModelError(nameof(month), "Informe o primeiro dia do mês.");
            return ValidationProblem(ModelState);
        }

        return Ok(await ledger.GetMonthlyInsightsAsync(month, cancellationToken));
    }

    /// <summary>
    /// Lista uma página do mês, com filtros de conta, tipo, categoria e pendência de classificação.
    /// </summary>
    /// <remarks>Despesas com fatura confirmada entram no mês de billingDueDate. A data original permanece em transactionDate.</remarks>
    /// <param name="query">Primeiro dia do mês, página a partir de 1, tamanho de 1 a 100 e filtros. Use pendingCategoryReview para listar despesas importadas sem decisão manual, com ou sem sugestão.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Página em ordem decrescente de data e identificador, com totais de todo o conjunto filtrado.</returns>
    [HttpGet("history/paged")]
    [ProducesResponseType<MonthlyHistoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<ActionResult<MonthlyHistoryResponse>> GetPagedHistory(
        [FromQuery] HistoryQuery query, CancellationToken cancellationToken)
    {
        if (query.Month.Day != 1)
        {
            ModelState.AddModelError(nameof(query.Month), "Informe o primeiro dia do mês.");
            return ValidationProblem(ModelState);
        }

        return Ok(await ledger.GetPagedHistoryAsync(query, cancellationToken));
    }

    /// <summary>
    /// Lista uma página de lançamentos por conta no mês da movimentação ou do vencimento da fatura.
    /// </summary>
    /// <remarks>Despesas com fatura confirmada incluem billingDueDate e preservam a data original em transactionDate.</remarks>
    /// <param name="month" example="2026-10-01">Primeiro dia do mês, no formato AAAA-MM-01.</param>
    /// <param name="query">Página a partir de 1 e tamanho de 1 a 100.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Os lançamentos da página em ordem decrescente de data e identificador, ou uma lista vazia.</returns>
    [HttpGet("history")]
    [ProducesResponseType<IReadOnlyList<AccountTransactionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<AccountTransactionResponse>>> GetHistory(
        [FromQuery, BindRequired] DateOnly month,
        [FromQuery] TransactionPageQuery query,
        CancellationToken cancellationToken)
    {
        if (month.Day != 1)
        {
            ModelState.AddModelError(nameof(month), "Informe o primeiro dia do mês.");
            return ValidationProblem(ModelState);
        }

        return Ok(await ledger.GetHistoryAsync(month, cancellationToken, query));
    }
}
