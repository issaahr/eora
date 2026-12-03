using System.Text.Json;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal sealed class PluggyMovementAliasConflict : Exception;

internal sealed record PluggyWindowDecision(Guid[] OutsideWindow, Guid[] NewMovements);
internal sealed record PluggyAccountAlias(Guid CurrentAccount, Guid OriginalAccount, Dictionary<Guid, Guid>? Movements,
    PluggyWindowDecision? Window = null);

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
        Dictionary<Guid, HashSet<Guid>> Movements, HashSet<Guid> SubmittedWindows, PluggyReferenceMap Previous);

    internal async Task<Snapshot> ObserveAsync(Guid itemId, string? savedMap, PluggyAccountAlias[]? mappings, CancellationToken token)
    {
        var previous = PluggyReferenceMap.Read(savedMap);
        var submitted = new PluggyReferenceMap(mappings ?? []);
        var aliases = previous.Accounts.Values.Where(a => !submitted.Accounts.Values.Any(s =>
            s.CurrentAccount == a.CurrentAccount || s.OriginalAccount == a.OriginalAccount)).ToList();
        foreach (var alias in submitted.Accounts.Values)
        {
            var prior = previous.Accounts.GetValueOrDefault(alias.CurrentAccount);
            var movements = prior?.OriginalAccount == alias.OriginalAccount && prior.Movements != null
                ? new Dictionary<Guid, Guid>(prior.Movements) : [];
            foreach (var pair in alias.Movements ?? []) movements[pair.Key] = pair.Value;
            aliases.Add(alias with { Movements = movements });
        }
        var map = new PluggyReferenceMap(aliases.ToArray());
        var observed = new Snapshot(map, [], [], submitted.Accounts.Values.Where(a => a.Window != null).Select(a => a.OriginalAccount).ToHashSet(), previous);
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
            if (submitted.Accounts.GetValueOrDefault(account.Id)?.Movements?.Keys.Any(id => !actual.Contains(id)) == true)
                throw Ambiguous();
            observed.Movements.Add(canonical, ids);
        }
        if (map.Accounts.Keys.Any(id => !returnedAccounts.Contains(id))) throw Ambiguous();
        return observed;
    }

    internal async Task ApplyAsync(Guid sourceId, Guid? expectedItem, string? expectedMap, Snapshot snapshot, CancellationToken token)
    {
        // Coordene a troca com a aquisição da trava do worker antes de alterar as referências externas.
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
        var windows = snapshot.Map.Accounts.Values.Where(a => a.Window != null)
            .ToDictionary(a => a.OriginalAccount, a => a.Window!);
        foreach (var group in references.GroupBy(r => r.ExternalAccountRef))
        {
            if (!Guid.TryParse(group.Key, out var account) || !snapshot.Movements.TryGetValue(account, out var observed))
                throw Ambiguous();
            var known = group.Select(r => Guid.Parse(r.ExternalMovementRef)).ToHashSet();
            // Mantenha os vínculos ausentes na janela. Uma saída junto de uma entrada pode indicar troca de ID.
            var absent = known.Except(observed).ToHashSet();
            var added = observed.Except(known).ToHashSet();
            var decision = windows.GetValueOrDefault(account);
            if (snapshot.SubmittedWindows.Contains(account))
            {
                if (decision?.OutsideWindow is not { Length: > 0 } outside || decision.NewMovements is not { Length: > 0 } fresh ||
                    !absent.SetEquals(outside)) throw Ambiguous();
                var prior = snapshot.Previous.Accounts.Values.SingleOrDefault(a => a.OriginalAccount == account)?.Window;
                bool replay = prior != null && absent.SetEquals(prior.OutsideWindow) &&
                    fresh.ToHashSet().SetEquals(prior.NewMovements) && fresh.All(observed.Contains);
                if (!added.SetEquals(fresh) && !replay) throw Ambiguous();
            }
            if (absent.Count == 0 || added.Count == 0) continue;
            if (decision == null || !absent.IsSubsetOf(decision.OutsideWindow)) throw Ambiguous();

            // Até gravar todas as entradas aprovadas, importe apenas os IDs conferidos.
            // Depois da gravação, uma ausência já conferida permite a leitura de compras posteriores.
            if (!known.IsSupersetOf(decision.NewMovements) && !added.IsSubsetOf(decision.NewMovements))
                throw Ambiguous();
        }
        foreach (var alias in snapshot.Map.Accounts.Values)
        {
            if (snapshot.SubmittedWindows.Contains(alias.OriginalAccount) &&
                !references.Any(r => r.ExternalAccountRef == alias.OriginalAccount.ToString("D"))) throw Ambiguous();
            if (!accounts.Any(a => a.ExternalAccountRef == alias.OriginalAccount.ToString("D")) ||
                alias.Movements?.Values.Any(id => !references.Any(r => r.ExternalAccountRef == alias.OriginalAccount.ToString("D") &&
                    r.ExternalMovementRef == id.ToString("D"))) == true) throw Ambiguous();
        }
    }

    private static ConflictException Ambiguous() => new(
        "Confira as referências anteriores e atuais. Confirme os IDs substituídos ou identifique os movimentos novos e os que saíram da janela.");
}
