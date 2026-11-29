using System.ComponentModel.DataAnnotations;
using HouseholdExpenseManager.Api.DTOs.Transaction.Request;
using HouseholdExpenseManager.Api.DTOs.Transaction.Response;
using HouseholdExpenseManager.Api.Services.Interfaces;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace HouseholdExpenseManager.Api.Controllers;

/// <summary>
/// Gerencia operações relacionadas às transações.
/// </summary>
[ApiController]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
[Route("api/[controller]")]
public sealed class TransactionController(
    ITransactionService service
) : ControllerBase
{
    /// <summary>
    /// Lança uma despesa manual em uma conta existente.
    /// </summary>
    /// <param name="request">Conta, descrição, valor em BRL e data da movimentação. O valor aceita número ou texto decimal com ponto.</param>
    /// <param name="idempotencyKey">Chave UUID opcional. Reutilize para repetir o mesmo lançamento após falha de comunicação.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>A despesa criada com o identificador e o nome da conta.</returns>
    [HttpPost("manual-expense")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<AccountTransactionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<AccountTransactionResponse>> CreateManualExpense(
        ManualTransactionRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        AccountTransactionResponse response = await service.CreateManualExpenseAsync(request, cancellationToken, idempotencyKey);
        return StatusCode(StatusCodes.Status201Created, response);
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
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<AccountTransactionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<AccountTransactionResponse>> UpdateManualExpense(
        int id,
        ManualTransactionRequest request,
        [FromHeader(Name = "X-Transaction-Version"), Required] uint? version,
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
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteManualExpense(int id, [FromHeader(Name = "X-Transaction-Version"), Required] uint? version,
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
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<AccountTransactionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<AccountTransactionResponse>> CreateManualIncome(
        ManualTransactionRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        AccountTransactionResponse response = await service.CreateManualIncomeAsync(request, cancellationToken, idempotencyKey);
        return StatusCode(StatusCodes.Status201Created, response);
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
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<AccountTransactionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<AccountTransactionResponse>> UpdateManualIncome(
        int id,
        ManualTransactionRequest request,
        [FromHeader(Name = "X-Transaction-Version"), Required] uint? version,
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
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteManualIncome(int id, [FromHeader(Name = "X-Transaction-Version"), Required] uint? version,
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
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<AccountTransactionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<AccountTransactionResponse>> CreateManualTransfer(
        ManualTransferRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        AccountTransactionResponse response = await service.CreateManualTransferAsync(request, cancellationToken, idempotencyKey);
        return StatusCode(StatusCodes.Status201Created, response);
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
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<AccountTransactionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<AccountTransactionResponse>> UpdateManualTransfer(
        int id, ManualTransferRequest request, [FromHeader(Name = "X-Transaction-Version"), Required] uint? version,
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
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteManualTransfer(int id, [FromHeader(Name = "X-Transaction-Version"), Required] uint? version,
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
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<TransactionCategoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<TransactionCategoryResponse>> SetCategory(
        int id,
        SetTransactionCategoryRequest request,
        [FromHeader(Name = "X-Transaction-Version"), Required] uint? version,
        CancellationToken cancellationToken)
    {
        return Ok(await service.SetCategoryAsync(id, request, cancellationToken, version!.Value));
    }

    /// <summary>
    /// Consolida o Livro-caixa de todas as contas e compara gastos por categoria com o mês anterior.
    /// </summary>
    /// <param name="month" example="2026-10-01">Primeiro dia do mês, no formato AAAA-MM-01.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Totais e gastos por categoria, com comparação quando os dois meses têm receitas ou despesas.</returns>
    [HttpGet("history/insights")]
    [ProducesResponseType<MonthlyInsightsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<MonthlyInsightsResponse>> GetMonthlyInsights(
        [FromQuery, BindRequired] DateOnly month,
        CancellationToken cancellationToken)
    {
        if (month.Day != 1)
        {
            ModelState.AddModelError(nameof(month), "Informe o primeiro dia do mês.");
            return ValidationProblem(ModelState);
        }

        return Ok(await service.GetMonthlyInsightsAsync(month, cancellationToken));
    }

    /// <summary>
    /// Lista uma página do mês, com filtros opcionais de conta, tipo e categoria.
    /// </summary>
    /// <param name="query">Primeiro dia do mês, página a partir de 1, tamanho de 1 a 100 e filtros. Use uma categoria específica ou selecione Sem categoria.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Página em ordem decrescente de data e identificador, com totais de todo o conjunto filtrado.</returns>
    [HttpGet("history/paged")]
    [ProducesResponseType<MonthlyHistoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<MonthlyHistoryResponse>> GetPagedHistory(
        [FromQuery] HistoryQuery query, CancellationToken cancellationToken)
    {
        if (query.Month.Day != 1)
        {
            ModelState.AddModelError(nameof(query.Month), "Informe o primeiro dia do mês.");
            return ValidationProblem(ModelState);
        }

        return Ok(await service.GetPagedHistoryAsync(query, cancellationToken));
    }

    /// <summary>
    /// Lista uma página de lançamentos por conta no mês da movimentação.
    /// </summary>
    /// <param name="month" example="2026-10-01">Primeiro dia do mês, no formato AAAA-MM-01.</param>
    /// <param name="query">Página a partir de 1 e tamanho de 1 a 100.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Os lançamentos da página em ordem decrescente de data e identificador, ou uma lista vazia.</returns>
    [HttpGet("history")]
    [ProducesResponseType<IReadOnlyList<AccountTransactionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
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

        return Ok(await service.GetHistoryAsync(month, cancellationToken, query));
    }

    /// <summary>
    /// Cria uma nova transação.
    /// </summary>
    /// <param name="request">Dados da transação.</param>
    /// <returns>A transação criada.</returns>
    [HttpPost]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(
        typeof(TransactionResponse),
        StatusCodes.Status201Created
    )]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Create(
        CreateTransactionRequest request)
    {
        TransactionResponse response =
            await service.CreateAsync(request);

        return StatusCode(
            StatusCodes.Status201Created,
            response
        );
    }


    /// <summary>
    /// Lista uma página de transações legadas.
    /// </summary>
    /// <param name="query">Página a partir de 1 e tamanho de 1 a 100.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Transações da página em ordem decrescente de criação.</returns>
    [HttpGet]
    [ProducesResponseType(
        typeof(IReadOnlyList<TransactionResponse>),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetAll([FromQuery] TransactionPageQuery query, CancellationToken cancellationToken)
    {
        IReadOnlyList<TransactionResponse> response =
            await service.GetAllAsync(query, cancellationToken);

        return Ok(response);
    }


    /// <summary>
    /// Lista uma página das transações legadas de uma pessoa.
    /// </summary>
    /// <param name="personId">Identificador da pessoa.</param>
    /// <param name="query">Página a partir de 1 e tamanho de 1 a 100.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Transações da pessoa na página em ordem decrescente de criação.</returns>
    [HttpGet("person/{personId:int}")]
    [ProducesResponseType(
        typeof(IReadOnlyList<TransactionResponse>),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetByPerson(
        int personId, [FromQuery] TransactionPageQuery query, CancellationToken cancellationToken)
    {
        IReadOnlyList<TransactionResponse> response =
            await service.GetByPersonAsync(personId, query, cancellationToken);

        return Ok(response);
    }
}
