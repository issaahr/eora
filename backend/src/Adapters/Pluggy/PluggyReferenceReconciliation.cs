using System.Text.Json;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal sealed record PluggyAccountAlias(Guid CurrentAccount, Guid OriginalAccount, Dictionary<Guid, Guid>? Movements);

internal sealed class PluggyReferenceMap
{
    internal IReadOnlyDictionary<Guid, PluggyAccountAlias> Accounts { get; }

    internal PluggyReferenceMap(PluggyAccountAlias[] aliases)
    {
        if (aliases.Any(a => a == null || a.CurrentAccount == Guid.Empty || a.OriginalAccount == Guid.Empty ||
            a.Movements?.Any(m => m.Key == Guid.Empty || m.Value == Guid.Empty) == true) ||
            aliases.DistinctBy(a => a.CurrentAccount).Count() != aliases.Length ||
            aliases.DistinctBy(a => a.OriginalAccount).Count() != aliases.Length)
            throw new BusinessException("Confira as referências únicas de contas e movimentos.");
        Accounts = aliases.ToDictionary(a => a.CurrentAccount);
    }

    internal static PluggyReferenceMap Read(string? json) =>
        new(json == null ? [] : JsonSerializer.Deserialize<PluggyAccountAlias[]>(json)!);
    internal Guid Account(Guid current) => Accounts.GetValueOrDefault(current)?.OriginalAccount ?? current;
    internal Guid Movement(Guid account, Guid current) =>
        Accounts.GetValueOrDefault(account)?.Movements?.GetValueOrDefault(current, current) ?? current;
    internal IngestionMovementInput Translate(Guid account, Guid movement, IngestionMovementInput input) => input with
    {
        ExternalAccountRef = Account(account).ToString("D"), ExternalMovementRef = Movement(account, movement).ToString("D")
    };
}

internal sealed class PluggyReferenceReconciliation(AppDbContext db, PluggyClient client, TimeProvider clock)
{
    internal sealed record Snapshot(PluggyReferenceMap Map, Dictionary<Guid, IngestionAccountKind> Accounts,
        Dictionary<Guid, HashSet<Guid>> Movements);

    internal async Task<Snapshot> ObserveAsync(Guid itemId, string? savedMap, PluggyAccountAlias[]? mappings, CancellationToken token)
    {
        var map = mappings == null ? PluggyReferenceMap.Read(savedMap) : new(mappings);
        var observed = new Snapshot(map, [], []);
        HashSet<Guid> returnedAccounts = [];
        await foreach (var account in client.ReadAccountsAsync(itemId, token))
        {
            if (account.ItemId != itemId || account.Id == Guid.Empty) throw new PluggyReadException();
            var kind = PluggyWireValues.ParseAccountKind(account.Type, account.Subtype);
            if (kind == IngestionAccountKind.Unclassified) continue;
            returnedAccounts.Add(account.Id);
            var canonical = map.Account(account.Id);
            if (!observed.Accounts.TryAdd(canonical, kind)) throw Ambiguous();
            HashSet<Guid> ids = [];
            HashSet<Guid> actual = [];
            await foreach (var page in client.ReadTransactionsAsync(account.Id, null, token))
            foreach (var movement in page)
            {
                if (movement.AccountId != account.Id || movement.Id == Guid.Empty) throw new PluggyReadException();
                if (actual.Add(movement.Id) && !ids.Add(map.Movement(account.Id, movement.Id))) throw Ambiguous();
            }
            if (mappings != null && map.Accounts.GetValueOrDefault(account.Id)?.Movements?.Keys.Any(id => !actual.Contains(id)) == true)
                throw Ambiguous();
            observed.Movements.Add(canonical, ids);
        }
        if (map.Accounts.Keys.Any(id => !returnedAccounts.Contains(id))) throw Ambiguous();
        return observed;
    }

    internal async Task ApplyAsync(Guid sourceId, Guid? expectedItem, string? expectedMap, Snapshot snapshot, CancellationToken token)
    {
        // Serialize the handoff with lease acquisition before changing the provider references.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT "ItemId" FROM "PluggyConnections" WHERE "SourceId" = {sourceId} AND "WorkspaceId" = {db.WorkspaceId} FOR UPDATE
            """, token);
        var current = await db.PluggyConnections.AsNoTracking().SingleAsync(c => c.SourceId == sourceId && c.WorkspaceId == db.WorkspaceId, token);
        var connection = await db.PluggyConnections.SingleAsync(c => c.WorkspaceId == db.WorkspaceId && c.SourceId == sourceId, token);
        if (current.CurrentItemId != expectedItem || current.ReferenceMap != expectedMap || current.LeaseUntil > clock.GetUtcNow())
            throw new ConflictException("A conexão mudou durante a conferência. Tente novamente.");
        await ValidateAsync(sourceId, snapshot, token);
        connection.ReferenceMap = snapshot.Map.Accounts.Count == 0 ? null : JsonSerializer.Serialize(snapshot.Map.Accounts.Values);
    }

    internal async Task ValidateAsync(Guid sourceId, Snapshot snapshot, CancellationToken token)
    {
        var accounts = await db.IngestionAccountLinks.Where(a => a.SourceId == sourceId && a.WorkspaceId == db.WorkspaceId)
            .Select(a => new { a.ExternalAccountRef, a.Kind }).ToListAsync(token);
        var references = await db.IngestionMovementReferences.Where(r => r.SourceId == sourceId && r.WorkspaceId == db.WorkspaceId)
            .Select(r => new { r.ExternalAccountRef, r.ExternalMovementRef }).ToListAsync(token);
        if (accounts.Any(a => !Guid.TryParse(a.ExternalAccountRef, out var id) ||
            !snapshot.Accounts.TryGetValue(id, out var kind) || kind != a.Kind)) throw Ambiguous();
        foreach (var group in references.GroupBy(r => r.ExternalAccountRef))
        {
            if (!Guid.TryParse(group.Key, out var account) || !snapshot.Movements.TryGetValue(account, out var observed))
                throw Ambiguous();
            var known = group.Select(r => Guid.Parse(r.ExternalMovementRef)).ToHashSet();
            // Missing history stays linked. A simultaneous disappearance and appearance could be an ID change.
            if (!known.IsSubsetOf(observed) && observed.Except(known).Any()) throw Ambiguous();
        }
        foreach (var alias in snapshot.Map.Accounts.Values)
        {
            if (!accounts.Any(a => a.ExternalAccountRef == alias.OriginalAccount.ToString("D")) ||
                alias.Movements?.Values.Any(id => !references.Any(r => r.ExternalAccountRef == alias.OriginalAccount.ToString("D") &&
                    r.ExternalMovementRef == id.ToString("D"))) == true) throw Ambiguous();
        }
    }

    private static ConflictException Ambiguous() => new(
        "Confira as referências anteriores e atuais. Informe as correspondências de contas e movimentos para retomar a leitura.");
}
