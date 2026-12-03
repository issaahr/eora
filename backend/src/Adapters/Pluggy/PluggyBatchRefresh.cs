using System.Text.Json;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Entities.Ingestion;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

public interface IBankBatchRefresh
{
    /// <summary>Relê da mesma origem os movimentos de cartão ainda em revisão antes da tentativa manual.</summary>
    /// <param name="batchId">Lote do espaço atual.</param>
    /// <param name="token">Cancelamento da leitura.</param>
    /// <returns>Tarefa concluída quando as novas observações estão disponíveis para processamento.</returns>
    Task RefreshAsync(Guid batchId, CancellationToken token);
}

internal sealed class PluggyBatchRefresh(AppDbContext db, IImportStore store, PluggyOptions options,
    BankConnectionSettings settings, TimeProvider clock, PluggyClient? client = null) : IBankBatchRefresh
{
    /// <inheritdoc />
    public async Task RefreshAsync(Guid batchId, CancellationToken token)
    {
        var batch = await store.GetBatchAsync(batchId, token);
        var source = await db.PluggyConnections.AsNoTracking().SingleOrDefaultAsync(c =>
            c.WorkspaceId == db.WorkspaceId && c.SourceId == batch.SourceId, token);
        if (source == null) return;
        if (source.Status == PluggySyncStatus.AwaitingReconciliation || source.Profile != options.Profile || source.InstitutionKey == null || client == null)
            throw new ConflictException("Identifique a origem e habilite seu perfil antes de reler o lote.");
        if (settings.Profile == BankConnectionProfile.MeuPluggy &&
            !settings.CanLinkPersonal(await db.Users.Where(user => user.Workspace.Id == db.WorkspaceId && user.IsEnabled)
                .Select(user => user.Username).SingleOrDefaultAsync(token)))
            throw new ConflictException("A releitura pessoal exige o espaço do titular.");
        var pending = batch.Items.Where(CanRemap).Select(i => JsonSerializer.Deserialize<IngestionMovementInput>(i.Payload)!)
            .Select(m => (m.ExternalAccountRef, m.ExternalMovementRef)).ToHashSet();
        if (pending.Count == 0) return;
        var itemId = source.CurrentItemId ?? source.ItemId;
        var item = await client.ReadAuthorizedItemAsync(itemId, clock.GetUtcNow(), token);
        if (item.Connector!.Id != source.ConnectorId) throw new ConflictException("A instituição da origem mudou.");
        Dictionary<(string, string), IngestionMovementInput> refreshed = [];
        var map = PluggyReferenceMap.Read(source.ReferenceMap);
        await foreach (var account in client.ReadAccountsAsync(itemId, token))
        {
            if (account.ItemId != itemId || account.Id == Guid.Empty) throw new PluggyReadException();
            string accountRef = map.Account(account.Id).ToString("D");
            var kind = PluggyWireValues.ParseAccountKind(account.Type, account.Subtype);
            if (kind != IngestionAccountKind.CreditCard || !pending.Any(key => key.ExternalAccountRef == accountRef)) continue;
            var cycles = await client.ReadCyclesAsync(account.Id, token);
            await foreach (var page in client.ReadTransactionsAsync(account.Id, null, token))
            foreach (var raw in page)
            {
                var key = (accountRef, map.Movement(account.Id, raw.Id).ToString("D"));
                if (pending.Contains(key))
                    refreshed[key] = map.Translate(account.Id, raw.Id, PluggyMovementMapper.Map(source.SourceId, account, kind, raw, cycles, item.Connector));
            }
        }
        await store.InTransactionAsync(async () =>
        {
            if (!await db.PluggyConnections.AnyAsync(c => c.SourceId == source.SourceId && c.WorkspaceId == db.WorkspaceId &&
                c.CurrentItemId == source.CurrentItemId && c.ReferenceMap == source.ReferenceMap &&
                c.Status != PluggySyncStatus.AwaitingReconciliation && c.InstitutionKey == source.InstitutionKey && c.Profile == options.Profile, token))
                throw new ConflictException("O vínculo mudou durante a releitura.");
            foreach (var previous in batch.Items.Where(CanRemap))
            {
                var current = await store.GetItemAsync(batchId, previous.Number, token);
                if (!CanRemap(current) || current.Attempts != previous.Attempts || current.Payload != previous.Payload) continue;
                var old = JsonSerializer.Deserialize<IngestionMovementInput>(current.Payload)!;
                if (old.SourceRef == source.SourceId && refreshed.TryGetValue((old.ExternalAccountRef, old.ExternalMovementRef), out var update))
                    current.Payload = JsonSerializer.Serialize(update);
            }
            await store.SaveAsync(token);
        }, token);
    }

    private static bool CanRemap(ImportBatchItem item) =>
        item.Status is ImportItemStatus.NeedsReview or ImportItemStatus.Provisional && !item.ReviewedBillingMonth.HasValue;
}
