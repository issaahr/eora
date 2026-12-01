using HouseholdExpenseManager.Api.DTOs.Ingestion;

namespace HouseholdExpenseManager.Api.Services.Interfaces;

/// <summary>Recebe lotes de adaptadores autorizados e coordena a reconciliação no espaço atual.</summary>
public interface IImportService
{
    /// <summary>Registra os movimentos para execução posterior.</summary>
    /// <param name="sourceId">Origem autorizada no espaço.</param>
    /// <param name="movements">Movimentos traduzidos pelo adaptador.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Identificador persistente do lote.</returns>
    /// <param name="batchIdentity">Identidade reservada pelo chamador quando a execução precisa retomar um lote conhecido.</param>
    Task<Guid> RecordAsync(Guid sourceId, IReadOnlyList<IngestionMovementInput> movements, CancellationToken cancellationToken,
        Guid? batchIdentity = null);

    /// <summary>Executa ou reprocessa os itens elegíveis de um lote.</summary>
    /// <param name="batchId">Identificador do lote previamente registrado.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Resultado atualizado do lote.</returns>
    Task<ImportBatchDetail> ProcessAsync(Guid batchId, CancellationToken cancellationToken);

    /// <summary>Lista os lotes do espaço em páginas, dos mais recentes aos mais antigos.</summary>
    /// <param name="page">Número da página, a partir de um.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Lotes da página e indicação de uma próxima página.</returns>
    Task<ImportBatchPage> ListAsync(int page, CancellationToken cancellationToken);

    /// <summary>Consulta o resultado de um lote e suas pendências.</summary>
    /// <param name="batchId">Identificador do lote.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Resumo, itens e possíveis correspondências.</returns>
    Task<ImportBatchDetail> GetAsync(Guid batchId, CancellationToken cancellationToken);

    /// <summary>Resolve uma possível duplicata usando a decisão do usuário.</summary>
    /// <param name="batchId">Identificador do lote.</param>
    /// <param name="number">Número do item dentro do lote.</param>
    /// <param name="request">Decisão de vincular ou manter o lançamento separado.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Resultado atualizado do lote.</returns>
    Task<ImportBatchDetail> ResolveAsync(Guid batchId, int number, ResolveImportItemRequest request, CancellationToken cancellationToken);

    /// <summary>Confirma o vencimento de uma cobrança de planilha pendente, mantendo sua referência.</summary>
    /// <param name="batchId">Identificador do lote de planilha.</param>
    /// <param name="number">Número do item dentro do lote.</param>
    /// <param name="request">Vencimento confirmado da fatura.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Resultado do lote após reconciliar a cobrança confirmada.</returns>
    Task<ImportBatchDetail> ConfirmBillingDateAsync(Guid batchId, int number, ConfirmImportBillingDateRequest request,
        CancellationToken cancellationToken);

    /// <summary>Aplica ou reconhece uma divergência financeira sem criar outro lançamento.</summary>
    /// <param name="batchId">Identificador do lote.</param>
    /// <param name="number">Número do item no lote.</param>
    /// <param name="request">Decisão e versão do Livro-caixa mostrada na revisão.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Resultado atualizado do lote.</returns>
    Task<ImportBatchDetail> ResolveSourceChangeAsync(Guid batchId, int number, ResolveImportSourceChangeRequest request,
        CancellationToken cancellationToken);
}
