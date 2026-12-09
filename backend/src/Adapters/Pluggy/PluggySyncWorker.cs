using Eora.Api.Configuration;
using System.Security.Cryptography;
using System.Text.Json;
using Eora.Api.Data;
using Eora.Api.DTOs.Ingestion;
using Eora.Api.Data.Ingestion;
using Eora.Api.Enums;
using Eora.Api.Rules;
using Eora.Api.Security;
using Eora.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Eora.Api.Adapters.Pluggy;

internal sealed class PluggySyncWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<PluggySyncWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan SyncInterval = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan WatermarkOverlap = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(PollInterval, clock);
        do
        {
            try
            {
                while (await ProcessNextAsync(stoppingToken))
                {
                    stoppingToken.ThrowIfCancellationRequested();
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("O agendador Pluggy aguardará nova tentativa após {ErrorType}.", exception.GetType().Name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task<bool> ProcessNextAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        DateTimeOffset started = clock.GetUtcNow();
        await database.Set<PluggyEventReceipt>().Where(receipt => receipt.ReceivedAt < started.AddDays(-7))
            .ExecuteDeleteAsync(cancellationToken);
        var settings = scope.ServiceProvider.GetRequiredService<BankConnectionSettings>();
        var profile = settings.Profile;
        var eligible = database.PluggyConnections.Where(connection => connection.Status != PluggySyncStatus.AwaitingReconciliation &&
            connection.Status != PluggySyncStatus.Disconnected && connection.Profile == profile && connection.InstitutionKey != null && connection.NextAttemptAt <= started &&
            (connection.LeaseUntil == null || connection.LeaseUntil <= started));
        if (profile == BankConnectionProfile.MeuPluggy)
            eligible = eligible.Where(connection => database.Set<PluggyPersonalAssignment>().Any(entry => entry.WorkspaceId == connection.WorkspaceId));
        var connection = await eligible.AsNoTracking().OrderBy(connection => connection.NextAttemptAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (connection is null) return false;

        var lease = Guid.NewGuid();
        var leased = database.PluggyConnections.Where(entry => entry.ItemId == connection.ItemId && entry.LeaseId == lease);
        if (await eligible.Where(entry => entry.ItemId == connection.ItemId && entry.CurrentItemId == connection.CurrentItemId &&
                entry.ReferenceMap == connection.ReferenceMap).ExecuteUpdateAsync(update => update
                .SetProperty(entry => entry.LeaseId, lease)
                .SetProperty(entry => entry.LeaseUntil, started.Add(LeaseDuration)), cancellationToken) == 0)
        {
            return true;
        }

        bool authorized = profile == BankConnectionProfile.MeuPluggy
            ? await PluggyPersonalAccess.AllowsAsync(database, settings, connection.WorkspaceId, cancellationToken)
            : await database.Users.AnyAsync(user => user.Workspace.Id == connection.WorkspaceId && user.IsEnabled, cancellationToken);
        var status = PluggySyncStatus.Ready;
        TimeSpan delay = SyncInterval;
        int failures = 0;
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attempt.CancelAfter(LeaseDuration - PollInterval);
        try
        {
            if (!authorized) throw new PluggyReadException(reauthorizationRequired: true);
            scope.ServiceProvider.GetRequiredService<WorkspaceScope>().SetBackgroundWorkspace(connection.WorkspaceId);
            scope.ServiceProvider.GetRequiredService<EfImportStore>().VerifyBankReadAsync = async token =>
            {
                // O bloqueio da origem dura até o commit. Uma leitura substituída não pode gravar uma página atrasada.
                var active = await database.Database.SqlQuery<Guid>($"""
                    SELECT "ItemId" AS "Value" FROM "PluggyConnections"
                    WHERE "ItemId" = {connection.ItemId} AND "WorkspaceId" = {connection.WorkspaceId}
                      AND "LeaseId" = {lease} AND "LeaseUntil" > {clock.GetUtcNow()}
                    FOR SHARE
                    """).ToListAsync(token);
                if (active.Count == 0) throw new ReadLeaseLost();
            };
            await ReadConnectionAsync(scope.ServiceProvider, connection, started, attempt.Token);
        }
        catch (ReadLeaseLost)
        {
            return true;
        }
        catch (Exception error) when (error is ContinuityConflict or PluggyMovementAliasConflict)
        {
            status = PluggySyncStatus.AwaitingReconciliation;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            var readFailure = exception as PluggyReadException;
            bool reauth = readFailure is { ReauthorizationRequired: true };
            status = reauth ? PluggySyncStatus.ReauthorizationRequired : PluggySyncStatus.Failed;
            failures = Math.Min(connection.ConsecutiveFailures + 1, 6);
            var backoff = reauth ? TimeSpan.FromHours(24) : TimeSpan.FromMinutes(1 << failures);
            var retryAfter = readFailure?.Delay ?? TimeSpan.Zero;
            delay = backoff > retryAfter ? backoff : TimeSpan.FromTicks(Math.Min(retryAfter.Ticks, TimeSpan.FromDays(1).Ticks));
            logger.LogWarning("Sincronização Pluggy terminou em {Status} após {ErrorType}.", status, exception.GetType().Name);
        }

        DateTimeOffset completed = clock.GetUtcNow();
        DateTimeOffset next = completed.Add(delay);
        await leased.ExecuteUpdateAsync(update => update
            .SetProperty(entry => entry.LeaseId, (Guid?)null)
            .SetProperty(entry => entry.LeaseUntil, (DateTimeOffset?)null)
            .SetProperty(entry => entry.Status, entry => entry.Status == PluggySyncStatus.AwaitingReconciliation
                ? PluggySyncStatus.AwaitingReconciliation : status)
            .SetProperty(entry => entry.ConsecutiveFailures, failures)
            .SetProperty(entry => entry.LastSuccessAt, entry => status == PluggySyncStatus.Ready && entry.Status != PluggySyncStatus.AwaitingReconciliation
                ? started : entry.LastSuccessAt)
            .SetProperty(entry => entry.NextAttemptAt, entry => entry.LastSignalAt > started ? completed : next), cancellationToken);
        return true;
    }

    private sealed class ReadLeaseLost : Exception;
    private sealed class ContinuityConflict : Exception;

    private static async Task ReadConnectionAsync(IServiceProvider services, PluggyConnection connection,
        DateTimeOffset started, CancellationToken cancellationToken)
    {
        var client = services.GetRequiredService<PluggyClient>();
        var references = services.GetRequiredService<IIngestionReferenceStore>();
        var accounts = services.GetRequiredService<IAccountService>();
        var imports = services.GetRequiredService<IImportService>();
        var store = services.GetRequiredService<IImportStore>();
        var connector = (await client.ReadAuthorizedItemAsync(connection.CurrentItemId ?? connection.ItemId, started, cancellationToken)).Connector!;
        var database = services.GetRequiredService<AppDbContext>();
        if (connection.ConnectorId != connector.Id) throw new PluggyReadException(reauthorizationRequired: true);
        bool fullRefresh = connection.LastSuccessAt is null || connection.LastSignalAt > connection.LastSuccessAt;
        DateTimeOffset? createdAfter = fullRefresh ? null : connection.LastSuccessAt - WatermarkOverlap;
        var map = PluggyReferenceMap.Read(connection.ReferenceMap);
        PluggyReferenceReconciliation.Snapshot? verified = null;
        var existing = await database.IngestionAccountLinks.Where(a => a.SourceId == connection.SourceId &&
            a.WorkspaceId == connection.WorkspaceId).ToDictionaryAsync(a => a.ExternalAccountRef, a => a.Kind, cancellationToken);
        async Task VerifyWindowAsync()
        {
            if (verified != null) return;
            var reconciliation = services.GetRequiredService<PluggyReferenceReconciliation>();
            try
            {
                verified = await reconciliation.ObserveAsync(connection.CurrentItemId ?? connection.ItemId,
                    connection.ReferenceMap, null, cancellationToken);
                await reconciliation.ValidateAsync(connection.SourceId, verified, cancellationToken);
            }
            catch (Exceptions.ConflictException) { throw new ContinuityConflict(); }
        }
        await foreach (var account in client.ReadAccountsAsync(connection.CurrentItemId ?? connection.ItemId, cancellationToken))
        {
            if (account.ItemId != (connection.CurrentItemId ?? connection.ItemId) || account.Id == Guid.Empty) throw new PluggyReadException();
            var kind = PluggyWireValues.ParseAccountKind(account.Type, account.Subtype);
            if (kind == IngestionAccountKind.Unclassified) continue;
            var canonicalAccount = map.Account(account.Id);
            string externalAccount = canonicalAccount.ToString("D");
            if (existing.Count != 0 && (!existing.TryGetValue(externalAccount, out var previousKind) || previousKind != kind))
                await VerifyWindowAsync();
            if (verified != null && (!verified.Accounts.TryGetValue(canonicalAccount, out var verifiedKind) || verifiedKind != kind))
                throw new ContinuityConflict();
            await store.InTransactionAsync(async () =>
            {
                if (await references.ResolveAccountAsync(connection.SourceId, externalAccount, cancellationToken) is not null) return;
                string prefix = kind == IngestionAccountKind.CreditCard ? "Cartão" : "Conta";
                string institution = string.IsNullOrWhiteSpace(connection.BankName) ? "Pluggy" : connection.BankName.Trim();
                var created = await accounts.CreateAsync(new($"{prefix} {institution}", kind), cancellationToken);
                int accountId = created.Id;
                var accountEntry = await database.PersonalAccounts.SingleAsync(a => a.Id == accountId, cancellationToken);
                accountEntry.Name = $"{created.Name} (#{accountId})";
                await references.BindAccountAsync(connection.SourceId, externalAccount, accountId, kind, cancellationToken);
            }, cancellationToken);

            Dictionary<Guid, CardStatementCycle> bills = kind == IngestionAccountKind.CreditCard
                ? await client.ReadCyclesAsync(account.Id, cancellationToken) : [];
            await foreach (var page in client.ReadUnambiguousTransactionsAsync(account.Id, createdAfter, map, cancellationToken))
            {
                if (verified == null && existing.Count != 0)
                {
                    var ids = page.Select(m => map.Movement(account.Id, m.Id).ToString("D")).Distinct().ToArray();
                    int known = await database.IngestionMovementReferences.CountAsync(r => r.SourceId == connection.SourceId &&
                        r.WorkspaceId == connection.WorkspaceId && r.ExternalAccountRef == externalAccount &&
                        ids.Contains(r.ExternalMovementRef), cancellationToken);
                    if (known != ids.Length) await VerifyWindowAsync();
                }
                if (verified != null && page.Any(m => !verified.Movements[canonicalAccount].Contains(map.Movement(account.Id, m.Id))))
                    throw new ContinuityConflict();
                foreach (var chunk in page.Select(movement => map.Translate(account.Id, movement.Id, PluggyMovementMapper.Map(connection.SourceId, account, kind,
                    movement, bills, connector))).Chunk(ImportBatchRules.MaxMovements))
                {
                    await ProcessChunkAsync(services, imports, store, connection, chunk, cancellationToken);
                }
            }
        }
    }

    private static async Task ProcessChunkAsync(IServiceProvider services, IImportService imports, IImportStore store,
        PluggyConnection connection, IngestionMovementInput[] chunk, CancellationToken cancellationToken)
    {
        // The last completed read stays fixed across retries and changes after every successful read.
        Guid batch = new(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            PreviousSuccessfulRead = connection.LastSuccessAt,
            Movements = chunk
        })).AsSpan(0, 16));
        var database = services.GetRequiredService<AppDbContext>();
        await store.InTransactionAsync(async () =>
        {
            if (!await database.ImportBatches.AnyAsync(entry => entry.WorkspaceId == connection.WorkspaceId && entry.Id == batch,
                cancellationToken))
            {
                await imports.RecordAsync(connection.SourceId, chunk, cancellationToken, batch);
            }
        }, cancellationToken);
        var result = await imports.ProcessAsync(batch, cancellationToken);
        if (result.Items.Any(item => item.Status == ImportItemStatus.Failed))
        {
            throw new PluggyReadException();
        }
    }
}
