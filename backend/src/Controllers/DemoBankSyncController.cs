using HouseholdExpenseManager.Api.Adapters.Demo;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using Microsoft.AspNetCore.Mvc;

namespace HouseholdExpenseManager.Api.Controllers;

/// <summary>Executa a sincronização fictícia nas instalações de demonstração.</summary>
[ApiController]
[Route("api/imports/demo")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public sealed class DemoBankSyncController(DemoBankSync demo) : ControllerBase
{
    /// <summary>Importa um ciclo de dados bancários fictícios.</summary>
    /// <param name="cycle">Use 1 para a carga inicial e 2 para a atualização.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Resultado do lote de demonstração.</returns>
    [HttpPost("{cycle:int}")]
    [ProducesResponseType<ImportBatchDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    public async Task<ActionResult<ImportBatchDetail>> Run(int cycle, CancellationToken cancellationToken) =>
        Ok(await demo.RunAsync(cycle, cancellationToken));
}
