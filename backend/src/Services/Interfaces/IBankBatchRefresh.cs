using HouseholdExpenseManager.Api.DTOs.Ingestion;

namespace HouseholdExpenseManager.Api.Services.Interfaces;

public interface IBankBatchRefresh
{
    /// <summary>RelÃª da mesma origem os movimentos de cartÃ£o ainda em revisÃ£o antes da tentativa manual.</summary>
    /// <param name="batchId">Lote do espaÃ§o atual.</param>
    /// <param name="token">Cancelamento da leitura.</param>
    /// <returns>Tarefa concluÃ­da quando as novas observaÃ§Ãµes estÃ£o disponÃ­veis para processamento.</returns>
    Task<BatchRefreshResult?> RefreshAsync(Guid batchId, CancellationToken token);
}
