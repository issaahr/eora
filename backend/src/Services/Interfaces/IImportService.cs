using Eora.Api.DTOs.Ingestion;

namespace Eora.Api.Services.Interfaces;

/// <summary>Recebe lotes de adaptadores autorizados e coordena a reconciliação no espaço atual.</summary>
public interface IImportService
{
    /// <summary>Registra a natureza escolhida para um movimento de cartão em revisão.</summary>
    /// <param name="batchId">Lote do espaço autenticado.</param>
    /// <param name="number">Número do item no lote.</param>
    /// <param name="request">Tratamento financeiro confirmado pela pessoa.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Lote com as ações disponíveis após a decisão.</returns>
    Task<ImportBatchDetail> ReviewOperationAsync(Guid batchId, int number, ReviewCardOperationRequest request,
        CancellationToken cancellationToken);

    /// <summary>Confirma ou corrige o mês de uma despesa de cartão já no Histórico.</summary>
    /// <param name="id">Identificador do lançamento no espaço atual.</param>
    /// <param name="request">Mês selecionado e versão do lançamento apresentado.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    Task ReviewHistoryMonthAsync(int id, ReviewCardMonthRequest request, CancellationToken cancellationToken);

    /// <summary>Associa ou corrige o mês de uma cobrança apresentada em Importar.</summary>
    /// <param name="batchId">Identificador do lote.</param>
    /// <param name="number">Número do item.</param>
    /// <param name="request">Mês escolhido e versão do lançamento, quando já vinculado.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>O lote após aplicar a decisão.</returns>
    Task<ImportBatchDetail> ReviewImportMonthAsync(Guid batchId, int number, ReviewCardMonthRequest request,
        CancellationToken cancellationToken);

    /// <summary>Confirma em uma operação todas as cobranças selecionadas com a mesma previsão.</summary>
    /// <param name="batchId">Identificador do lote.</param>
    /// <param name="request">Mês previsto e itens com suas versões apresentadas.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>O lote atualizado após a confirmação.</returns>
    Task<ImportBatchDetail> ReviewImportMonthsAsync(Guid batchId, ReviewCardMonthBatchRequest request,
        CancellationToken cancellationToken);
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
    /// <param name="skipItems">Números dos itens ausentes da releitura que conservam a tentativa anterior.</param>
    Task<ImportBatchDetail> ProcessAsync(Guid batchId, CancellationToken cancellationToken, IReadOnlySet<int>? skipItems = null);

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

    /// <summary>Lista correspondências atuais em ordem crescente de identificador.</summary>
    /// <param name="batchId">Lote do espaço autenticado.</param>
    /// <param name="number">Número do item em revisão.</param>
    /// <param name="afterId">Último identificador já exibido, ou zero para a primeira página.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Até vinte correspondências e a indicação de continuidade.</returns>
    Task<ImportMatchPage> GetMatchesAsync(Guid batchId, int number, int afterId, CancellationToken cancellationToken);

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
