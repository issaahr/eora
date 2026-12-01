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
public sealed class SavingsGoalController(SavingsGoalService service, SavingsContributionService contributions) : ControllerBase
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
    /// <param name="creationKey">Chave reutilizada nas tentativas do mesmo cadastro.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Meta cadastrada e seu endereço.</returns>
    [HttpPost]
    [ProducesResponseType<SavingsGoalResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<SavingsGoalResponse>> Create(
        [Required] SavingsGoalRequest request, [FromHeader(Name = "Idempotency-Key"), Required] Guid? creationKey,
        CancellationToken cancellationToken)
    {
        if (creationKey == Guid.Empty)
        {
            ModelState.AddModelError(nameof(creationKey), "Informe uma chave de cadastro válida.");
            return ValidationProblem(ModelState);
        }
        var goal = await service.CreateAsync(request, creationKey!.Value, cancellationToken);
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

    /// <summary>Lista os aportes registrados em uma meta.</summary>
    /// <param name="id">Identificador interno da meta.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Aportes e transferências vinculadas.</returns>
    [HttpGet("{id:int}/contributions")]
    [ProducesResponseType<IReadOnlyList<SavingsContributionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<SavingsContributionResponse>>> ListContributions(
        int id, CancellationToken cancellationToken)
        => Ok(await contributions.ListAsync(id, cancellationToken));

    /// <summary>Lista transferências próprias disponíveis para vincular a um aporte.</summary>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <param name="page">Página, a partir de um.</param>
    /// <returns>Transferências sem aporte e indicação de próxima página.</returns>
    [HttpGet("available-transfers")]
    [ProducesResponseType<SavingsTransferPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<SavingsTransferPage>> ListAvailableTransfers(CancellationToken cancellationToken,
        [FromQuery, Range(1, SavingsContributionService.LastTransferPage)] int page = 1)
        => Ok(await contributions.ListAvailableTransfersAsync(page, cancellationToken));

    /// <summary>Registra ou corrige o aporte indicado.</summary>
    /// <param name="id">Identificador interno da meta.</param>
    /// <param name="contributionId">UUID do aporte. Reutilize o UUID para repetir um registro.</param>
    /// <param name="request">Valor explícito e identificador opcional da transferência própria.</param>
    /// <param name="version">Versão do aporte para uma correção. Omitir ao registrar.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Aporte persistido e sua versão.</returns>
    [HttpPut("{id:int}/contributions/{contributionId:guid}")]
    [ProducesResponseType<SavingsContributionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<SavingsContributionResponse>> SaveContribution(int id, Guid contributionId,
        [Required] SavingsContributionRequest request, [FromHeader(Name = VersionHeader)] Guid? version,
        CancellationToken cancellationToken)
    {
        if (contributionId == Guid.Empty)
        {
            ModelState.AddModelError(nameof(contributionId), "Informe um identificador de aporte válido.");
            return ValidationProblem(ModelState);
        }

        return Ok(await contributions.SaveAsync(id, contributionId, request, version, cancellationToken));
    }

    /// <summary>Cancela um aporte e libera a transferência vinculada.</summary>
    /// <param name="id">Identificador interno da meta.</param>
    /// <param name="contributionId">UUID do aporte.</param>
    /// <param name="version">Versão do aporte retornada pela última consulta.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Resposta sem conteúdo quando o aporte está cancelado.</returns>
    [HttpPut("{id:int}/contributions/{contributionId:guid}/cancellation")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    public async Task<IActionResult> CancelContribution(int id, Guid contributionId,
        [FromHeader(Name = VersionHeader), Required] Guid? version, CancellationToken cancellationToken)
    {
        await contributions.CancelAsync(id, contributionId, version!.Value, cancellationToken);
        return NoContent();
    }
}
