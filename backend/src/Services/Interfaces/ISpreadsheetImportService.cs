using HouseholdExpenseManager.Api.DTOs.Ingestion;

namespace HouseholdExpenseManager.Api.Services.Interfaces;

/// <summary>Prepara planilhas para ingestão e confirma lotes no espaço autenticado.</summary>
public interface ISpreadsheetImportService
{
    /// <summary>Identifica as abas e os valores da coluna de conta.</summary>
    /// <param name="file">Conteúdo da planilha.</param>
    /// <param name="extension">Extensão do arquivo.</param>
    /// <param name="sheet">Aba selecionada, quando aplicável.</param>
    /// <returns>Estrutura tabular disponível para prévia.</returns>
    SpreadsheetInspection Inspect(byte[] file, string extension, string? sheet);

    /// <summary>Valida a planilha e prepara sua confirmação.</summary>
    /// <param name="file">Conteúdo da planilha.</param>
    /// <param name="extension">Extensão do arquivo.</param>
    /// <param name="sheet">Aba selecionada, quando aplicável.</param>
    /// <param name="mapping">Vínculos de conta da planilha.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Prévias por linha e autorização para confirmar as linhas válidas.</returns>
    Task<SpreadsheetPreview> PreviewAsync(byte[] file, string extension, string? sheet, SpreadsheetMapping mapping,
        CancellationToken cancellationToken);

    /// <summary>Registra ou reutiliza o lote da prévia confirmada e solicita o processamento.</summary>
    /// <param name="file">Conteúdo da planilha.</param>
    /// <param name="extension">Extensão do arquivo.</param>
    /// <param name="sheet">Aba selecionada, quando aplicável.</param>
    /// <param name="mapping">Vínculos de conta da planilha.</param>
    /// <param name="token">Autorização emitida na prévia.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Resultado do lote registrado ou reutilizado.</returns>
    Task<ImportBatchDetail> ConfirmAsync(byte[] file, string extension, string? sheet, SpreadsheetMapping mapping,
        string token, CancellationToken cancellationToken);
}
