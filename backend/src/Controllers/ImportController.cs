using System.ComponentModel.DataAnnotations;
using Eora.Api.DTOs.Ingestion;
using Eora.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Eora.Api.Controllers;

/// <summary>Monitora e reprocessa os lotes registrados por adaptadores do espaço autenticado.</summary>
[ApiController]
[Route("api/imports")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public sealed class ImportController(IImportService service, IBankBatchRefresh bankRefresh) : ControllerBase
{
    /// <summary>Confirma a natureza e o tratamento de um movimento de cartão.</summary>
    /// <param name="batchId">Lote do espaço atual.</param>
    /// <param name="number">Número do item.</param>
    /// <param name="request">Uma das opções retornadas em operationChoices.</param>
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

    /// <summary>Confirma juntas as compras do lote com a mesma previsão de mês.</summary>
    /// <param name="batchId">Identificador do lote.</param>
    /// <param name="request">Mês previsto e lista de itens com suas versões.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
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

    /// <summary>Confirma ou corrige o mês de uma compra de cartão apresentada no lote.</summary>
    /// <param name="batchId">Identificador do lote.</param>
    /// <param name="number">Número do item.</param>
    /// <param name="request">Mês em AAAA-MM-01 e versão do lançamento quando informada no lote.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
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

    /// <summary>Resolve alterações de valor, data ou vencimento na origem.</summary>
    /// <param name="batchId">Identificador do lote.</param>
    /// <param name="number">Número do item em revisão.</param>
    /// <param name="request">Decisão e versão do lançamento consultado.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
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

    /// <summary>Confirma o vencimento de uma cobrança de cartão pendente em um lote de planilha.</summary>
    /// <param name="batchId">Identificador do lote de planilha.</param>
    /// <param name="number">Número do item no lote.</param>
    /// <param name="request">Data confirmada de vencimento da fatura.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Resultado do lote com a cobrança reconciliada ou encaminhada para revisão de duplicata.</returns>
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

    /// <summary>Lista os lotes do espaço autenticado em páginas de até 50 registros.</summary>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <param name="page">Número da página, a partir de um.</param>
    /// <returns>Lotes com contagens, horário da última tentativa e indicação de próxima página.</returns>
    [HttpGet]
    [ProducesResponseType<ImportBatchPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<ImportBatchPage>> List(
        CancellationToken cancellationToken, [FromQuery, Range(1, int.MaxValue)] int page = 1) =>
        Ok(await service.ListAsync(page, cancellationToken));

    /// <summary>Consulta um lote com os resultados e as correspondências disponíveis.</summary>
    /// <param name="batchId">Identificador retornado na lista de lotes.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
    /// <returns>Resumo e resultados por item.</returns>
    [HttpGet("{batchId:guid}")]
    [ProducesResponseType<ImportBatchDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<ImportBatchDetail>> Get(Guid batchId, CancellationToken cancellationToken) =>
        Ok(await service.GetAsync(batchId, cancellationToken));

    /// <summary>Lista correspondências atuais em ordem crescente de identificador.</summary>
    /// <param name="batchId">Lote do espaço autenticado.</param>
    /// <param name="number">Número do item em revisão.</param>
    /// <param name="afterId">Último identificador já exibido, ou zero para a primeira página.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Até vinte correspondências e a indicação de continuidade.</returns>
    [HttpGet("{batchId:guid}/items/{number:int}/matches")]
    [ProducesResponseType<ImportMatchPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<ImportMatchPage>> GetMatches(Guid batchId, int number, CancellationToken cancellationToken,
        [FromQuery, Range(0, int.MaxValue)] int afterId = 0) =>
        Ok(await service.GetMatchesAsync(batchId, number, afterId, cancellationToken));

    /// <summary>Executa sob demanda os itens elegíveis de um lote registrado.</summary>
    /// <param name="batchId">Identificador do lote a processar ou reprocessar.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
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

    /// <summary>Resolve uma possível duplicata sem substituir o lançamento existente.</summary>
    /// <param name="batchId">Identificador do lote em revisão.</param>
    /// <param name="number">Número do item no lote.</param>
    /// <param name="request">Decisão de manter separado ou ID de uma correspondência atual.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da requisição.</param>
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
