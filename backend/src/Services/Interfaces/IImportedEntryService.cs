namespace Eora.Api.Services.Interfaces;

public interface IImportedEntryService
{
    /// <summary>Altera a visibilidade preservando as referências de ingestão e a identidade financeira.</summary>
    /// <param name="id">Identificador do lançamento vinculado à importação.</param>
    /// <param name="stricken">Indica se o lançamento deve ficar riscado.</param>
    /// <param name="version">Versão conhecida do lançamento.</param>
    /// <param name="token">Cancelamento da operação.</param>
    /// <returns>Operação concluída após persistir a decisão.</returns>
    Task SetStrickenAsync(int id, bool stricken, uint version, CancellationToken token);
}
