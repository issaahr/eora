using Eora.Api.Data;
using Eora.Api.Data.Configurations;
using Eora.Api.Exceptions;
using Eora.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Eora.Api.Services;

internal sealed class ImportedEntryService(AppDbContext db, IImportStore store) : IImportedEntryService
{
    /// <inheritdoc />
    public async Task SetStrickenAsync(int id, bool stricken, uint version, CancellationToken token)
    {
        try
        {
            await store.InTransactionAsync(async () =>
            {
                var entry = await db.WorkspaceTransactions.SingleOrDefaultAsync(t => t.Id == id &&
                    db.IngestionMovementReferences.Any(r => r.WorkspaceId == db.WorkspaceId && r.TransactionId == id), token)
                    ?? throw new NotFoundException("Lançamento importado não encontrado.");
                if (entry.IsStricken == stricken) return;
                if (entry.Version != version) throw new ConflictException("O lançamento mudou. Consulte o Livro-caixa.");
                entry.IsStricken = stricken;
                await db.SaveChangesAsync(token);
            }, token);
        }
        catch (ImportWriteException error) when (error.InnerException?.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: SavingsContributionConfiguration.VisibleTransferForeignKey })
        {
            throw new ConflictException("Desvincule o aporte antes de riscar a transferência.");
        }
        catch (ImportWriteException error) when (error.IsConcurrencyConflict)
        {
            throw new ConflictException("O lançamento mudou. Consulte o Livro-caixa.");
        }
    }
}
