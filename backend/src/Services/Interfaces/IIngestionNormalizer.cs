using HouseholdExpenseManager.Api.DTOs.Ingestion;

namespace HouseholdExpenseManager.Api.Services.Interfaces;

/// <summary>Valida movimentos dos adaptadores no contexto do espaço pessoal autorizado.</summary>
public interface IIngestionNormalizer
{
    /// <summary>Prepara um movimento e seu resultado para o fluxo de reconciliação.</summary>
    /// <param name="input">Movimento com referências e dados traduzidos para o contrato interno.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da operação.</param>
    /// <returns>Resultado de validação e candidato à reconciliação quando a origem é válida.</returns>
    Task<IngestionNormalizationResult> NormalizeAsync(IngestionMovementInput input, CancellationToken cancellationToken);
}
