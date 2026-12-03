using System.Security.Cryptography;
using System.Text.Json;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Rules;
using HouseholdExpenseManager.Api.Security;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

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
        var eligible = database.PluggyConnections.Where(connection => connection.NextAttemptAt <= started &&
            (connection.LeaseUntil == null || connection.LeaseUntil <= started));
        var connection = await eligible.AsNoTracking().OrderBy(connection => connection.NextAttemptAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (connection is null) return false;

        var lease = Guid.NewGuid();
        var leased = database.PluggyConnections.Where(entry => entry.ItemId == connection.ItemId && entry.LeaseId == lease);
        if (await eligible.Where(entry => entry.ItemId == connection.ItemId).ExecuteUpdateAsync(update => update
                .SetProperty(entry => entry.LeaseId, lease)
                .SetProperty(entry => entry.LeaseUntil, started.Add(LeaseDuration)), cancellationToken) == 0)
        {
            return true;
        }

        bool authorized = await database.Users.AnyAsync(user => user.Workspace.Id == connection.WorkspaceId &&
            user.IsEnabled, cancellationToken);
        var status = PluggySyncStatus.Ready;
        TimeSpan delay = SyncInterval;
        int failures = 0;
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attempt.CancelAfter(LeaseDuration - PollInterval);
        try
        {
            if (!authorized) throw new PluggyReadException(reauthorizationRequired: true);
            scope.ServiceProvider.GetRequiredService<WorkspaceScope>().SetBackgroundWorkspace(connection.WorkspaceId);
            await ReadConnectionAsync(scope.ServiceProvider, connection, started, attempt.Token);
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
            .SetProperty(entry => entry.Status, status)
            .SetProperty(entry => entry.ConsecutiveFailures, failures)
            .SetProperty(entry => entry.LastSuccessAt, entry => status == PluggySyncStatus.Ready ? started : entry.LastSuccessAt)
            .SetProperty(entry => entry.NextAttemptAt, entry => entry.LastSignalAt > started ? completed : next), cancellationToken);
        return true;
    }

    private static async Task ReadConnectionAsync(IServiceProvider services, PluggyConnection connection,
        DateTimeOffset started, CancellationToken cancellationToken)
    {
        var client = services.GetRequiredService<PluggyClient>();
        var references = services.GetRequiredService<IIngestionReferenceStore>();
        var accounts = services.GetRequiredService<IAccountService>();
        var imports = services.GetRequiredService<IImportService>();
        var store = services.GetRequiredService<IImportStore>();
        var connector = (await client.ReadAuthorizedItemAsync(connection.ItemId, started, cancellationToken)).Connector!;
        var database = services.GetRequiredService<AppDbContext>();
        if (connection.ConnectorId is null)
        {
            string name = PluggyConnectionService.DisplayName(connector);
            await database.PluggyConnections.Where(entry => entry.ItemId == connection.ItemId && entry.ConnectorId == null)
                .ExecuteUpdateAsync(update => update.SetProperty(entry => entry.ConnectorId, connector.Id)
                    .SetProperty(entry => entry.BankName, name), cancellationToken);
        }
        bool fullRefresh = connection.LastSuccessAt is null || connection.LastSignalAt > connection.LastSuccessAt;
        DateTimeOffset? createdAfter = fullRefresh ? null : connection.LastSuccessAt - WatermarkOverlap;
        await foreach (var account in client.ReadAccountsAsync(connection.ItemId, cancellationToken))
        {
            if (account.ItemId != connection.ItemId || account.Id == Guid.Empty) throw new PluggyReadException();
            var kind = PluggyWireValues.ParseAccountKind(account.Type, account.Subtype);
            if (kind == IngestionAccountKind.Unclassified) continue;
            string externalAccount = account.Id.ToString("D");
            await store.InTransactionAsync(async () =>
            {
                if (await references.ResolveAccountAsync(connection.SourceId, externalAccount, cancellationToken) is not null) return;
                var matches = await (from link in database.IngestionAccountLinks
                                     join source in database.PluggyConnections on link.SourceId equals source.SourceId
                                     where link.WorkspaceId == connection.WorkspaceId && source.WorkspaceId == connection.WorkspaceId &&
                                           source.ConnectorId == connector.Id && link.ExternalAccountRef == externalAccount && link.Kind == kind
                                     select link.AccountId).Distinct().Take(2).ToListAsync(cancellationToken);
                if (matches.Count > 1) throw new PluggyReadException();
                int accountId = matches.Count == 1 ? matches[0] : (await accounts.CreateAsync(new(
                    kind == IngestionAccountKind.CreditCard ? "Cartão Pluggy" : "Conta Pluggy", kind), cancellationToken)).Id;
                await references.BindAccountAsync(connection.SourceId, externalAccount, accountId, kind, cancellationToken);
            }, cancellationToken);

            Dictionary<Guid, CardStatementCycle> bills = [];
            if (kind == IngestionAccountKind.CreditCard)
            {
                await foreach (var bill in client.ReadBillsAsync(account.Id, cancellationToken))
                {
                    if (bill.Id != Guid.Empty && PluggyMovementMapper.CivilDate(bill.DueDate) is DateOnly due &&
                        due != DateOnly.MinValue)
                    {
                        bills[bill.Id] = new(PluggyMovementMapper.CivilDate(bill.BillClosingDate), due);
                    }
                }
            }
            await foreach (var page in client.ReadTransactionsAsync(account.Id, createdAfter, cancellationToken))
            {
                foreach (var chunk in page.Select(movement => PluggyMovementMapper.Map(connection.SourceId, account, kind,
                    movement, bills, connector)).Chunk(ImportBatchRules.MaxMovements))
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
