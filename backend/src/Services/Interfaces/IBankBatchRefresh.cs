using HouseholdExpenseManager.Api.DTOs.Ingestion;

namespace HouseholdExpenseManager.Api.Services.Interfaces;

public interface IBankBatchRefresh
{
    /// <summary>Relê da mesma origem os movimentos de cartão ainda em revisão antes da tentativa manual.</summary>
    /// <param name="batchId">Lote do espaço atual.</param>
    /// <param name="token">Cancelamento da leitura.</param>
    /// <returns>Tarefa concluída quando as novas observações estão disponíveis para processamento.</returns>
    Task<BatchRefreshResult?> RefreshAsync(Guid batchId, CancellationToken token);
}
