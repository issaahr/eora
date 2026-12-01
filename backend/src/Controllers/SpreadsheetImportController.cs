using System.Text.Json;
using System.Text.Json.Serialization;
using HouseholdExpenseManager.Api.Adapters.Spreadsheets;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HouseholdExpenseManager.Api.Controllers;

/// <summary>Inspeciona, valida e confirma arquivos CSV e XLSX no espaço autenticado.</summary>
[ApiController]
[Route("api/imports/spreadsheet")]
[Consumes("multipart/form-data")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public sealed class SpreadsheetImportController(ISpreadsheetImportService service) : ControllerBase
{
    private static readonly JsonSerializerOptions MappingJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    /// <summary>Lista abas visíveis e valores encontrados na coluna de conta.</summary>
    /// <param name="upload">Arquivo e nome da aba, quando escolhida.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Estrutura do arquivo para preparar o mapeamento.</returns>
    [HttpPost("inspect")]
    [ProducesResponseType<SpreadsheetInspection>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SpreadsheetInspection>> Inspect([FromForm] SpreadsheetUpload upload, CancellationToken cancellationToken) =>
        Ok(service.Inspect(await ReadFileAsync(upload.File, cancellationToken), Path.GetExtension(upload.File.FileName), upload.Sheet));

    /// <summary>Valida as linhas da aba e gera um token para confirmar as linhas aceitas.</summary>
    /// <param name="upload">Arquivo, aba e mapeamento de conta em JSON no campo mapping.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Linhas, erros e token quando a prévia pode ser confirmada.</returns>
    [HttpPost("preview")]
    [ProducesResponseType<SpreadsheetPreview>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<SpreadsheetPreview>> Preview([FromForm] SpreadsheetPreviewUpload upload, CancellationToken cancellationToken) =>
        Ok(await service.PreviewAsync(await ReadFileAsync(upload.File, cancellationToken), Path.GetExtension(upload.File.FileName),
            upload.Sheet, ParseMapping(upload.Mapping), cancellationToken));

    /// <summary>Confirma a prévia e processa o lote pela reconciliação.</summary>
    /// <param name="upload">Arquivo, aba, mapeamento em JSON e token que correspondem à prévia.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Resultado do lote, inclusive em caso de reenvio idempotente.</returns>
    [HttpPost("confirm")]
    [ProducesResponseType<ImportBatchDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<ImportBatchDetail>> Confirm([FromForm] SpreadsheetConfirmationUpload upload, CancellationToken cancellationToken) =>
        Ok(await service.ConfirmAsync(await ReadFileAsync(upload.File, cancellationToken), Path.GetExtension(upload.File.FileName),
            upload.Sheet, ParseMapping(upload.Mapping), upload.PreviewToken, cancellationToken));

    private static SpreadsheetMapping ParseMapping(string mapping)
    {
        try
        {
            return JsonSerializer.Deserialize<SpreadsheetMapping>(mapping, MappingJson)
                ?? throw new BusinessException("Informe o mapeamento das contas.");
        }
        catch (JsonException)
        {
            throw new BusinessException("O mapeamento das contas deve ser um JSON válido.");
        }
    }

    private static async Task<byte[]> ReadFileAsync(IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length > SpreadsheetReader.MaxFileBytes)
        {
            throw new BadHttpRequestException("O arquivo excede o limite de importação.", StatusCodes.Status413PayloadTooLarge);
        }
        using MemoryStream buffer = new((int)file.Length);
        await file.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }
}
