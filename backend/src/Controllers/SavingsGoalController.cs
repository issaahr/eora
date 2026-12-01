using System.ComponentModel.DataAnnotations;
using HouseholdExpenseManager.Api.DTOs.SavingsGoal;
using HouseholdExpenseManager.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace HouseholdExpenseManager.Api.Controllers;

/// <summary>Gerencia metas de economia do espaço pessoal.</summary>
[ApiController]
[Route("api/savings-goals")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public sealed class SavingsGoalController(SavingsGoalService service) : ControllerBase
{
    internal const string VersionHeader = "X-Savings-Goal-Version";

    /// <summary>Lista as metas do espaço autenticado.</summary>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Metas e progresso atual.</returns>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SavingsGoalResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SavingsGoalResponse>>> List(CancellationToken cancellationToken)
        => Ok(await service.ListAsync(cancellationToken));

    /// <summary>Consulta uma meta do espaço autenticado.</summary>
    /// <param name="id">Identificador interno da meta.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Meta com progresso atual.</returns>
    [HttpGet("{id:int}")]
    [ProducesResponseType<SavingsGoalResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<SavingsGoalResponse>> Get(int id, CancellationToken cancellationToken)
        => Ok(await service.GetAsync(id, cancellationToken));

    /// <summary>Cadastra uma meta de economia.</summary>
    /// <param name="request">Nome, valor-alvo e prazo. O valor aceita texto decimal com ponto.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Meta cadastrada e seu endereço.</returns>
    [HttpPost]
    [ProducesResponseType<SavingsGoalResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<SavingsGoalResponse>> Create(
        [Required] SavingsGoalRequest request, CancellationToken cancellationToken)
    {
        var goal = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = goal.Id }, goal);
    }

    /// <summary>Altera os dados de uma meta de economia.</summary>
    /// <param name="id">Identificador interno da meta.</param>
    /// <param name="request">Nome, valor-alvo e prazo atualizados.</param>
    /// <param name="version">Versão retornada pela última consulta.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Meta atualizada.</returns>
    [HttpPut("{id:int}")]
    [ProducesResponseType<SavingsGoalResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<SavingsGoalResponse>> Update(int id, [Required] SavingsGoalRequest request,
        [FromHeader(Name = VersionHeader), Required] Guid? version, CancellationToken cancellationToken)
        => Ok(await service.UpdateAsync(id, request, version!.Value, cancellationToken));
}
