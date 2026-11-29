using HouseholdExpenseManager.Api.DTOs.Account.Request;
using HouseholdExpenseManager.Api.DTOs.Account.Response;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HouseholdExpenseManager.Api.Controllers;

/// <summary>
/// Gerencia as contas manuais do espaço financeiro.
/// </summary>
[ApiController]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
[Route("api/[controller]")]
public sealed class AccountController(IAccountService service) : ControllerBase
{
    /// <summary>
    /// Lista as contas disponíveis para lançamento manual.
    /// </summary>
    /// <returns>Contas ordenadas por nome. Retorna uma lista vazia quando ainda não há contas.</returns>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AccountResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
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
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<AccountResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<AccountResponse>> Create(
        CreateAccountRequest request,
        CancellationToken cancellationToken)
    {
        AccountResponse response = await service.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }
}
