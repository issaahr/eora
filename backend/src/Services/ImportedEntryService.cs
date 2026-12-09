using Eora.Api.Data;
using Eora.Api.Data.Configurations;
using System.Text.Json;
using Eora.Api.DTOs.Ingestion;
using Eora.Api.DTOs.Transaction.Request;
using Eora.Api.Exceptions;
using Eora.Api.Rules;
using Eora.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Eora.Api.Services;

internal sealed class ImportedEntryService(AppDbContext db, IImportStore store) : IImportedEntryService
{
    /// <inheritdoc />
    public async Task EditAsync(int id, ImportedEntryEditRequest request, uint version, CancellationToken token)
    {
        try
        {
            await store.InTransactionAsync(async () =>
            {
                var links = await db.IngestionMovementReferences.Where(r => r.WorkspaceId == db.WorkspaceId &&
                    r.TransactionId == id).ToListAsync(token);
                var entry = await store.FindTransactionAsync(id, token);
                if (entry is null || links.Count == 0) throw new NotFoundException("Lançamento importado não encontrado.");
                if (entry.Version != version) throw new ConflictException("O lançamento mudou. Consulte o Livro-caixa.");
                if (request.Amount != entry.Amount && await db.BankLinkedEntryIds.ContainsAsync(id, token))
                    throw new ConflictException("O valor deste lançamento vem do banco.");
                var purchaseMonth = CardStatementCycle.StartOfMonth(request.TransactionDate);
                if (entry.BillingDueDate is null && entry.ReviewedBillingMonth is null && entry.BillingForecastMonth < purchaseMonth)
                    throw new BusinessException("Revise o mês da fatura antes de mover a compra para depois da previsão.");
                if (entry.BillingDueDate < request.TransactionDate ||
                    entry.ReviewedBillingMonth < purchaseMonth)
                    throw new BusinessException("Confira a data da compra e o mês da fatura.");

                string description = request.Description.Trim();
                foreach (var link in links)
                {
                    link.ReviewedSourceAmount ??= entry.Amount;
                    link.ReviewedSourceDate ??= entry.TransactionDate;
                    if (description != entry.Description && link.EditedSourceDescription is null)
                    {
                        var payload = await db.ImportBatchItems.Where(i => i.WorkspaceId == db.WorkspaceId &&
                            i.Batch.ObservationOrder == link.LastObservedBatchOrder && i.Number == link.LastObservedItemNumber)
                            .Select(i => i.Payload).SingleOrDefaultAsync(token);
                        link.EditedSourceDescription = payload is null ? entry.Description :
                            JsonSerializer.Deserialize<IngestionMovementInput>(payload)!.Description.Trim();
                    }
                }
                entry.Description = description;
                entry.Amount = request.Amount;
                entry.TransactionDate = request.TransactionDate;
                await store.SaveAsync(token);
            }, token);
        }
        catch (ImportWriteException error) when (error.IsConcurrencyConflict)
        {
            throw new ConflictException("O lançamento mudou. Consulte o Livro-caixa.");
        }
    }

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
