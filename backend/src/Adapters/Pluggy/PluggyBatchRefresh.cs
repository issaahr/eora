using Eora.Api.Configuration;
using System.Text.Json;
using Eora.Api.Data;
using Eora.Api.Data.Ingestion;
using Eora.Api.DTOs.Ingestion;
using Eora.Api.Entities.Ingestion;
using Eora.Api.Enums;
using Eora.Api.Exceptions;
using Eora.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Eora.Api.Adapters.Pluggy;

internal sealed class PluggyBatchRefresh(AppDbContext db, EfImportStore store, PluggyOptions options,
    BankConnectionSettings settings, TimeProvider clock, PluggyClient? client = null) : IBankBatchRefresh
{
    /// <inheritdoc />
    public async Task<BatchRefreshResult?> RefreshAsync(Guid batchId, CancellationToken token)
    {
        var batch = await store.GetBatchAsync(batchId, token);
        var source = await db.PluggyConnections.AsNoTracking().SingleOrDefaultAsync(c =>
            c.WorkspaceId == db.WorkspaceId && c.SourceId == batch.SourceId, token);
        if (source == null) return null;
        if (source.Status is PluggySyncStatus.Disconnected or PluggySyncStatus.AwaitingReconciliation || source.Profile != options.Profile || source.InstitutionKey == null || client == null)
            throw new ConflictException("Identifique a origem e habilite seu perfil antes de reler o lote.");
        if (settings.Profile == BankConnectionProfile.MeuPluggy &&
            !await PluggyPersonalAccess.AllowsAsync(db, settings, db.WorkspaceId, token))
            throw new ConflictException("A releitura pessoal exige o espaço do titular.");
        // A mesma autorização protege a releitura e o processamento posterior dos itens nesta requisição.
        store.VerifyBankReadAsync = async cancellation =>
        {
            if (!await db.PluggyConnections.AnyAsync(c => c.SourceId == source.SourceId && c.WorkspaceId == db.WorkspaceId &&
                c.DisconnectVersion == source.DisconnectVersion && c.Status != PluggySyncStatus.Disconnected, cancellation))
                throw new ConflictException("A conexão mudou durante a releitura.");
        };
        var cards = (await db.IngestionAccountLinks.Where(a => a.WorkspaceId == db.WorkspaceId &&
            a.SourceId == source.SourceId && a.Kind == IngestionAccountKind.CreditCard)
            .Select(a => a.ExternalAccountRef).ToListAsync(token)).ToHashSet();
        var eligible = batch.Items.Where(CanRemap).Select(i =>
            (Item: i, Movement: JsonSerializer.Deserialize<IngestionMovementInput>(i.Payload)!))
            .Where(row => cards.Contains(row.Movement.ExternalAccountRef)).ToList();
        var pending = eligible.Select(row => row.Movement)
            .Select(m => (m.ExternalAccountRef, m.ExternalMovementRef)).ToHashSet();
        if (pending.Count == 0) return null;
        var itemId = source.CurrentItemId ?? source.ItemId;
        var item = await client.ReadAuthorizedItemAsync(itemId, clock.GetUtcNow(), token);
        if (item.Connector!.Id != source.ConnectorId) throw new ConflictException("A instituição da origem mudou.");
        Dictionary<(string, string), IngestionMovementInput> refreshed = [];
        var map = PluggyReferenceMap.Read(source.ReferenceMap);
        try
        {
            await foreach (var account in client.ReadAccountsAsync(itemId, token))
            {
                if (account.ItemId != itemId || account.Id == Guid.Empty) throw new PluggyReadException();
                string accountRef = map.Account(account.Id).ToString("D");
                var kind = PluggyWireValues.ParseAccountKind(account.Type, account.Subtype);
                if (kind != IngestionAccountKind.CreditCard || !pending.Any(key => key.ExternalAccountRef == accountRef)) continue;
                var cycles = await client.ReadCyclesAsync(account.Id, token);
                await foreach (var page in client.ReadUnambiguousTransactionsAsync(account.Id, null, map, token))
                foreach (var raw in page)
                {
                    var key = (accountRef, map.Movement(account.Id, raw.Id).ToString("D"));
                    if (pending.Contains(key))
                        refreshed[key] = map.Translate(account.Id, raw.Id, PluggyMovementMapper.Map(source.SourceId, account, kind, raw, cycles, item.Connector));
                }
            }
        }
        catch (PluggyMovementAliasConflict)
        {
            await db.PluggyConnections.Where(c => c.WorkspaceId == db.WorkspaceId && c.SourceId == source.SourceId &&
                c.CurrentItemId == source.CurrentItemId && c.ReferenceMap == source.ReferenceMap && c.Profile == source.Profile &&
                c.DisconnectVersion == source.DisconnectVersion && c.Status != PluggySyncStatus.Disconnected)
                .ExecuteUpdateAsync(update => update.SetProperty(c => c.Status, PluggySyncStatus.AwaitingReconciliation), token);
            throw new ConflictException("A origem devolveu referências conflitantes. Confira os IDs em Reconectar antes de reler.");
        }
        List<int> missing = [];
        int reobserved = 0;
        await store.InTransactionAsync(async () =>
        {
            if (!await db.PluggyConnections.AnyAsync(c => c.SourceId == source.SourceId && c.WorkspaceId == db.WorkspaceId &&
                c.CurrentItemId == source.CurrentItemId && c.ReferenceMap == source.ReferenceMap &&
                c.Status != PluggySyncStatus.AwaitingReconciliation && c.Status != PluggySyncStatus.Disconnected &&
                c.DisconnectVersion == source.DisconnectVersion && c.InstitutionKey == source.InstitutionKey && c.Profile == options.Profile, token))
                throw new ConflictException("O vínculo mudou durante a releitura.");
            foreach (var (previous, old) in eligible)
            {
                var current = await store.GetItemAsync(batchId, previous.Number, token);
                if (!CanRemap(current) || current.Attempts != previous.Attempts || current.Payload != previous.Payload)
                    throw new ConflictException("O lote mudou durante a releitura. Atualize e tente novamente.");
                if (old.SourceRef == source.SourceId && refreshed.TryGetValue((old.ExternalAccountRef, old.ExternalMovementRef), out var update))
                {
                    current.Payload = JsonSerializer.Serialize(update);
                    reobserved++;
                }
                else missing.Add(current.Number);
            }
            await store.SaveAsync(token);
        }, token);
        return new(reobserved, missing.Order().ToArray());
    }

    private static bool CanRemap(ImportBatchItem item) =>
        item.Status is ImportItemStatus.NeedsReview or ImportItemStatus.Provisional && !item.ReviewedBillingMonth.HasValue;
}
