using System.ComponentModel.DataAnnotations;
using HouseholdExpenseManager.Api.DTOs.CategoryLimit.Request;
using HouseholdExpenseManager.Api.DTOs.CategoryLimit.Response;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HouseholdExpenseManager.Api.Controllers;

/// <summary>Gerencia os tetos mensais recorrentes do espaço pessoal.</summary>
[ApiController]
[Route("api/category-limits")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public sealed class CategoryLimitController(ICategoryLimitService service) : ControllerBase
{
    internal const string VersionHeader = "X-Category-Limit-Version";

    /// <summary>Lista os tetos recorrentes cadastrados no espaço autenticado.</summary>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Limites ordenados pelo nome da categoria.</returns>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CategoryLimitResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryLimitResponse>>> GetAll(CancellationToken cancellationToken)
    {
        return Ok(await service.GetAllAsync(cancellationToken));
    }

    /// <summary>Lista o consumo dos tetos recorrentes do espaço no mês selecionado.</summary>
    /// <remarks>Despesas com fatura confirmada usam o mês do vencimento. As demais usam a data da movimentação.</remarks>
    /// <param name="query">Mês de referência, informado como o primeiro dia do mês.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Tetos, despesas agrupadas, valores restantes e excedentes.</returns>
    [HttpGet("usage")]
    [ProducesResponseType<CategoryLimitUsageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<CategoryLimitUsageResponse>> GetMonthlyUsage(
        [FromQuery] CategoryLimitUsageQuery query, CancellationToken cancellationToken)
    {
        return Ok(await service.GetMonthlyUsageAsync(query.Month, cancellationToken));
    }

    /// <summary>Consulta o teto recorrente de uma categoria.</summary>
    /// <param name="categoryId">Identificador interno da categoria.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>O teto atual da categoria no espaço autenticado.</returns>
    [HttpGet("{categoryId:int}")]
    [ProducesResponseType<CategoryLimitResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<CategoryLimitResponse>> Get(int categoryId, CancellationToken cancellationToken)
    {
        return Ok(await service.GetAsync(categoryId, cancellationToken));
    }

    /// <summary>Cadastra um teto recorrente para uma categoria do espaço autenticado.</summary>
    /// <param name="request">Categoria e valor do teto. O valor aceita número ou texto decimal com ponto.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>O teto cadastrado e o endereço para consultá-lo.</returns>
    [HttpPost]
    [ProducesResponseType<CategoryLimitResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<CategoryLimitResponse>> Create(
        [Required(ErrorMessage = "Informe o corpo da requisição.")] CreateCategoryLimitRequest request,
        CancellationToken cancellationToken)
    {
        CategoryLimitResponse response = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { categoryId = response.CategoryId }, response);
    }

    /// <summary>Altera o valor de um teto recorrente existente.</summary>
    /// <param name="categoryId">Identificador interno da categoria.</param>
    /// <param name="request">Novo valor do teto. Aceita número ou texto decimal com ponto.</param>
    /// <param name="version">Versão da última consulta ao teto.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>O teto atualizado.</returns>
    [HttpPut("{categoryId:int}")]
    [ProducesResponseType<CategoryLimitResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<CategoryLimitResponse>> Update(
        int categoryId,
        [Required(ErrorMessage = "Informe o corpo da requisição.")] UpdateCategoryLimitRequest request,
        [FromHeader(Name = VersionHeader), Required(ErrorMessage = "Informe a versão do limite.")] Guid? version,
        CancellationToken cancellationToken)
    {
        return Ok(await service.UpdateAsync(categoryId, request, version!.Value, cancellationToken));
    }

    /// <summary>Remove o teto recorrente de uma categoria.</summary>
    /// <param name="categoryId">Identificador interno da categoria.</param>
    /// <param name="version">Versão da última consulta ao teto.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Resposta sem conteúdo após a remoção.</returns>
    [HttpDelete("{categoryId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Delete(
        int categoryId,
        [FromHeader(Name = VersionHeader), Required(ErrorMessage = "Informe a versão do limite.")] Guid? version,
        CancellationToken cancellationToken)
    {
        await service.DeleteAsync(categoryId, version!.Value, cancellationToken);
        return NoContent();
    }
}
