using System.ComponentModel.DataAnnotations;
using HouseholdExpenseManager.Api.DTOs.Account.Request;
using HouseholdExpenseManager.Api.DTOs.Account.Response;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HouseholdExpenseManager.Api.Controllers;

/// <summary>
/// Gerencia as contas manuais do espaço financeiro.
/// </summary>
[ApiController]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
[Route("api/[controller]")]
public sealed class AccountController(IAccountService service) : ControllerBase
{
    /// <summary>
    /// Lista as contas disponíveis para lançamento manual.
    /// </summary>
    /// <returns>Contas ordenadas por nome. Retorna uma lista vazia quando ainda não há contas.</returns>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AccountResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<AccountResponse>>> GetAll(CancellationToken cancellationToken)
    {
        return Ok(await service.GetAllAsync(cancellationToken));
    }

    /// <summary>
    /// Cria uma conta manual.
    /// </summary>
    /// <param name="request">Nome da conta.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>A conta criada e seu identificador interno.</returns>
    [HttpPost]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<AccountResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public async Task<ActionResult<AccountResponse>> Create(
        [Required(ErrorMessage = "Informe o corpo da requisição.")] CreateAccountRequest request,
        CancellationToken cancellationToken)
    {
        AccountResponse response = await service.CreateAsync(request, cancellationToken);
        return Created((string?)null, response);
    }
}
