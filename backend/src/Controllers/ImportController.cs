using System.ComponentModel.DataAnnotations;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HouseholdExpenseManager.Api.Controllers;

/// <summary>Monitora e reprocessa os lotes registrados por adaptadores do espaÃ§o autenticado.</summary>
[ApiController]
[Route("api/imports")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public sealed class ImportController(IImportService service, IBankBatchRefresh bankRefresh) : ControllerBase
{
    /// <summary>Confirma a natureza e o tratamento de um movimento de cartÃ£o.</summary>
    /// <param name="batchId">Lote do espaÃ§o atual.</param>
    /// <param name="number">NÃºmero do item.</param>
    /// <param name="request">Uma das opÃ§Ãµes retornadas em operationChoices.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Resultado atualizado do lote.</returns>
    [HttpPost("{batchId:guid}/items/{number:int}/operation")]
    [ProducesResponseType<ImportBatchDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<ImportBatchDetail>> ReviewOperation(Guid batchId, int number,
        [Required] ReviewCardOperationRequest request, CancellationToken cancellationToken) =>
        Ok(await service.ReviewOperationAsync(batchId, number, request, cancellationToken));

    /// <summary>Confirma juntas as compras do lote com a mesma previsÃ£o de mÃªs.</summary>
    /// <param name="batchId">Identificador do lote.</param>
    /// <param name="request">MÃªs previsto e lista de itens com suas versÃµes.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisiÃ§Ã£o.</param>
    /// <returns>Resultado atualizado do lote.</returns>
    [HttpPost("{batchId:guid}/billing-month")]
    [ProducesResponseType<ImportBatchDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<ImportBatchDetail>> ReviewBillingMonths(Guid batchId,
        [Required] ReviewCardMonthBatchRequest request, CancellationToken cancellationToken) =>
        Ok(await service.ReviewImportMonthsAsync(batchId, request, cancellationToken));

    /// <summary>Confirma ou corrige o mÃªs de uma compra de cartÃ£o apresentada no lote.</summary>
    /// <param name="batchId">Identificador do lote.</param>
    /// <param name="number">NÃºmero do item.</param>
    /// <param name="request">MÃªs em AAAA-MM-01 e versÃ£o do lanÃ§amento quando informada no lote.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisiÃ§Ã£o.</param>
    /// <returns>Resultado atualizado do lote.</returns>
    [HttpPost("{batchId:guid}/items/{number:int}/billing-month")]
    [ProducesResponseType<ImportBatchDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<ImportBatchDetail>> ReviewBillingMonth(Guid batchId, int number,
        [Required] ReviewCardMonthRequest request, CancellationToken cancellationToken) =>
        Ok(await service.ReviewImportMonthAsync(batchId, number, request, cancellationToken));

    /// <summary>Resolve alteraÃ§Ãµes de valor, data ou vencimento na origem.</summary>
    /// <param name="batchId">Identificador do lote.</param>
    /// <param name="number">NÃºmero do item em revisÃ£o.</param>
    /// <param name="request">DecisÃ£o e versÃ£o do lanÃ§amento consultado.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisiÃ§Ã£o.</param>
    /// <returns>Resultado atualizado do lote.</returns>
    [HttpPost("{batchId:guid}/items/{number:int}/source-change")]
    [ProducesResponseType<ImportBatchDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<ImportBatchDetail>> ResolveSourceChange(Guid batchId, int number,
        ResolveImportSourceChangeRequest request, CancellationToken cancellationToken) =>
        Ok(await service.ResolveSourceChangeAsync(batchId, number, request, cancellationToken));

    /// <summary>Confirma o vencimento de uma cobranÃ§a de cartÃ£o pendente em um lote de planilha.</summary>
    /// <param name="batchId">Identificador do lote de planilha.</param>
    /// <param name="number">NÃºmero do item no lote.</param>
    /// <param name="request">Data confirmada de vencimento da fatura.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Resultado do lote com a cobranÃ§a reconciliada ou encaminhada para revisÃ£o de duplicata.</returns>
    [HttpPost("{batchId:guid}/items/{number:int}/billing-date")]
    [ProducesResponseType<ImportBatchDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<ImportBatchDetail>> ConfirmBillingDate(Guid batchId, int number,
        [Required] ConfirmImportBillingDateRequest request, CancellationToken cancellationToken) =>
        Ok(await service.ConfirmBillingDateAsync(batchId, number, request, cancellationToken));

    /// <summary>Lista os lotes do espaÃ§o autenticado em pÃ¡ginas de atÃ© 50 registros.</summary>
    /// <param name="cancellationToken">Sinal de cancelamento da requisiÃ§Ã£o.</param>
    /// <param name="page">NÃºmero da pÃ¡gina, a partir de um.</param>
    /// <returns>Lotes com contagens, horÃ¡rio da Ãºltima tentativa e indicaÃ§Ã£o de prÃ³xima pÃ¡gina.</returns>
    [HttpGet]
    [ProducesResponseType<ImportBatchPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<ImportBatchPage>> List(
        CancellationToken cancellationToken, [FromQuery, Range(1, int.MaxValue)] int page = 1) =>
        Ok(await service.ListAsync(page, cancellationToken));

    /// <summary>Consulta um lote com os resultados e as correspondÃªncias disponÃ­veis.</summary>
    /// <param name="batchId">Identificador retornado na lista de lotes.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisiÃ§Ã£o.</param>
    /// <returns>Resumo e resultados por item.</returns>
    [HttpGet("{batchId:guid}")]
    [ProducesResponseType<ImportBatchDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<ImportBatchDetail>> Get(Guid batchId, CancellationToken cancellationToken) =>
        Ok(await service.GetAsync(batchId, cancellationToken));

    /// <summary>Executa sob demanda os itens elegÃ­veis de um lote registrado.</summary>
    /// <param name="batchId">Identificador do lote a processar ou reprocessar.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisiÃ§Ã£o.</param>
    /// <returns>Resultados atualizados do lote.</returns>
    [HttpPost("{batchId:guid}/retry")]
    [ProducesResponseType<ImportBatchDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<ImportBatchDetail>> Retry(Guid batchId, CancellationToken cancellationToken)
    {
        var refresh = await bankRefresh.RefreshAsync(batchId, cancellationToken);
        var detail = await service.ProcessAsync(batchId, cancellationToken, refresh?.MissingItems.ToHashSet());
        return Ok(detail with { Refresh = refresh });
    }

    /// <summary>Resolve uma possÃ­vel duplicata sem substituir o lanÃ§amento existente.</summary>
    /// <param name="batchId">Identificador do lote em revisÃ£o.</param>
    /// <param name="number">NÃºmero do item no lote.</param>
    /// <param name="request">DecisÃ£o de manter separado ou ID de uma correspondÃªncia atual.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisiÃ§Ã£o.</param>
    /// <returns>Resultados atualizados do lote.</returns>
    [HttpPost("{batchId:guid}/items/{number:int}/resolve")]
    [ProducesResponseType<ImportBatchDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<ImportBatchDetail>> Resolve(
        Guid batchId, int number, [Required] ResolveImportItemRequest request, CancellationToken cancellationToken) =>
        Ok(await service.ResolveAsync(batchId, number, request, cancellationToken));
}
