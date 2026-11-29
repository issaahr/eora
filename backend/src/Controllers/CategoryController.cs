using System.ComponentModel.DataAnnotations;
using HouseholdExpenseManager.Api.DTOs.Category.Request;
using HouseholdExpenseManager.Api.DTOs.Category.Response;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HouseholdExpenseManager.Api.Controllers;

/// <summary>
/// Gerencia o catálogo interno de categorias.
/// </summary>
[ApiController]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
[Route("api/[controller]")]
public sealed class CategoryController(ICategoryService service) : ControllerBase
{
    /// <summary>
    /// Lista as categorias disponíveis no catálogo.
    /// </summary>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Categorias ordenadas pelo nome normalizado ou uma lista vazia.</returns>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CategoryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<CategoryResponse>>> GetAll(CancellationToken cancellationToken)
    {
        return Ok(await service.GetAllAsync(cancellationToken));
    }

    /// <summary>
    /// Cadastra uma categoria com um nome único.
    /// </summary>
    /// <param name="request">Nome da categoria. A comparação ignora caixa e espaços nas pontas.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>A categoria criada e seu identificador interno.</returns>
    [HttpPost]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<CategoryResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<ActionResult<CategoryResponse>> Create(
        [Required(ErrorMessage = "Informe o corpo da requisição.")] CreateCategoryRequest request,
        CancellationToken cancellationToken)
    {
        CategoryResponse response = await service.CreateAsync(request, cancellationToken);
        return Created((string?)null, response);
    }
}
