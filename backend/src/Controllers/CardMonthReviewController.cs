using System.ComponentModel.DataAnnotations;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HouseholdExpenseManager.Api.Controllers;

/// <summary>Confirma ou corrige o mês de uma despesa de cartão no Histórico.</summary>
[ApiController]
[Route("api/transaction/{id:int}/billing-month")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public sealed class CardMonthReviewController(IImportService service) : ControllerBase
{
    /// <summary>Registra o mês selecionado para uma despesa de cartão já no Histórico.</summary>
    /// <param name="id">Identificador interno da despesa.</param>
    /// <param name="request">Mês em AAAA-MM-01 e versão consultada no Histórico.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Resposta sem conteúdo após a gravação.</returns>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<IActionResult> Review(int id, [Required] ReviewCardMonthRequest request, CancellationToken cancellationToken)
    {
        await service.ReviewHistoryMonthAsync(id, request, cancellationToken);
        return NoContent();
    }
}
