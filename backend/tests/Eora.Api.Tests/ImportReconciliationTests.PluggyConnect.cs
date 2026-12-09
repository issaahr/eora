using Eora.Api.Configuration;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Eora.Api.Adapters.Pluggy;
using Eora.Api.Data;
using Eora.Api.Tests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Eora.Api.Tests;

public sealed partial class ImportReconciliationTests
{
    [PostgresFact]
    public async Task ConnectsTwoSandboxBanksAndRenewsOnlyTheRequestedItem()
    {
        using var provider = new ConnectProviderFixture();
        using var transport = new HttpClient(provider, disposeHandler: false) { BaseAddress = new("https://api.pluggy.ai") };
        string clientId = Guid.NewGuid().ToString("N");
        string signingSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await using var factory = CreateFactory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("BankConnections:Profile", "PluggySandbox");
            builder.UseSetting("Pluggy:ClientId", clientId);
            builder.UseSetting("Pluggy:ClientSecret", Guid.NewGuid().ToString("N"));
            builder.UseSetting("Pluggy:WebhookSecret", signingSecret);
            builder.UseSetting("Pluggy:SandboxConnectorIds:0", provider.FirstConnectorId.ToString());
            builder.UseSetting("Pluggy:SandboxConnectorIds:1", provider.SecondConnectorId.ToString());
            builder.UseSetting("Pluggy:OAuthRedirectUri", "https://homologacao.example.test/imports");
            builder.ConfigureServices(services =>
            {
                services.Remove(services.Single(service => service.ServiceType == typeof(IHostedService) &&
                    service.ImplementationType == typeof(PluggySyncWorker)));
                services.AddScoped(registry => new PluggyClient(transport, registry.GetRequiredService<PluggyOptions>()));
            });
        });
        var (owner, other) = await CreateUsersAsync(factory);
        using var browser = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var stranger = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        const string attempts = "/api/pluggy/connect/attempts";
        using var guest = await stranger.PostAsJsonAsync(attempts, new StartPluggyConnection(null));
        Assert.Equal(HttpStatusCode.Unauthorized, guest.StatusCode);
        using var ownerLogin = await TestSession.LoginAsync(browser, username: owner.Username);
        using var otherLogin = await TestSession.LoginAsync(stranger, username: other.Username);
        using var noCsrf = await browser.PostAsJsonAsync(attempts, new StartPluggyConnection(null));
        Assert.Equal(HttpStatusCode.BadRequest, noCsrf.StatusCode);

        async Task<PluggyConnectSession> StartAsync(Guid? source = null)
        {
            using var response = await PostAsync(browser, attempts, new StartPluggyConnection(source));
            response.EnsureSuccessStatusCode();
            Assert.True(response.Headers.CacheControl?.NoStore);
            return (await response.Content.ReadFromJsonAsync<PluggyConnectSession>())!;
        }

        Task<HttpResponseMessage> CompleteAsync(HttpClient requester, PluggyConnectSession attempt, Guid? item = null) =>
            PostAsync(requester, $"{attempts}/{attempt.AttemptId:D}/complete", new CompletePluggyConnection(item));

        var first = await StartAsync();
        Assert.Null(first.ItemId);
        Assert.True(first.Sandbox);
        Assert.Equal(2, first.ConnectorIds.Length);
        Assert.Equal(first.AttemptId, provider.LastTokenAttempt);
        Assert.Null(provider.LastTokenTarget);
        var firstItem = provider.Authorize(first.AttemptId, provider.FirstConnectorId, "Primeiro banco fictício");

        using var forbidden = await CompleteAsync(stranger, first, firstItem);
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
        var competing = await StartAsync();
        var competingItem = provider.Authorize(competing.AttemptId, provider.FirstConnectorId, "Primeiro banco fictício");
        var parallel = await Task.WhenAll(CompleteAsync(browser, first, firstItem), CompleteAsync(browser, competing, competingItem));
        Assert.Single(parallel, result => result.StatusCode == HttpStatusCode.Conflict);
        using var complete = Assert.Single(parallel, result => result.IsSuccessStatusCode);
        if (!parallel[0].IsSuccessStatusCode) (first, firstItem) = (competing, competingItem);
        complete.EnsureSuccessStatusCode();
        var firstSource = (await complete.Content.ReadFromJsonAsync<PluggyLinkResult>())!.SourceId;
        using var repeated = await CompleteAsync(browser, first, firstItem);
        Assert.Equal(firstSource, (await repeated.Content.ReadFromJsonAsync<PluggyLinkResult>())!.SourceId);

        var second = await StartAsync();
        using var substituted = await CompleteAsync(browser, second, firstItem);
        Assert.Equal(HttpStatusCode.NotFound, substituted.StatusCode);
        var secondItem = provider.Authorize(second.AttemptId, provider.SecondConnectorId, "Segundo banco fictício");
        using var waiting = await CompleteAsync(browser, second);
        Assert.Equal(HttpStatusCode.Conflict, waiting.StatusCode);
        long seconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string payload = JsonSerializer.Serialize(new
        {
            itemId = secondItem, clientId, clientUserId = second.AttemptId.ToString("D"),
            eventId = Guid.NewGuid(), @event = "item/created"
        });
        byte[] signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(signingSecret), Encoding.UTF8.GetBytes($"{seconds}.{payload}"));
        using var signal = new HttpRequestMessage(HttpMethod.Post, "/api/pluggy/webhook")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };
        signal.Headers.Add("X-Pluggy-Signature", $"t={seconds},v1={Convert.ToHexString(signature)}");
        using var accepted = await browser.SendAsync(signal);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        using var resumed = await CompleteAsync(browser, second);
        resumed.EnsureSuccessStatusCode();
        var secondSource = (await resumed.Content.ReadFromJsonAsync<PluggyLinkResult>())!.SourceId;
        Assert.NotEqual(firstSource, secondSource);

        var worker = new PluggySyncWorker(factory.Services.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System, NullLogger<PluggySyncWorker>.Instance);
        Assert.True(await worker.ProcessNextAsync(default));
        Assert.True(await worker.ProcessNextAsync(default));
        var initial = (await browser.GetFromJsonAsync<PluggySyncOverview[]>("/api/pluggy/status"))!;
        Assert.Equal(2, initial.Length);
        Assert.All(initial, entry => Assert.Equal(BankConnectionStatus.Ready, entry.Status));
        var accountLabels = await InWorkspaceAsync(factory, owner.Workspace.Id, services =>
            services.GetRequiredService<AppDbContext>().PersonalAccounts.OrderBy(a => a.Id).ToArrayAsync());
        Assert.Equal(2, accountLabels.Length);
        foreach (var name in new[] { "Primeiro banco fictício", "Segundo banco fictício" })
            Assert.Single(accountLabels, a => a.Name == $"Conta {name} (#{a.Id})");
        var untouched = Assert.Single(initial, entry => entry.SourceId == secondSource);
        Assert.Equal("Segundo banco fictício", untouched.BankName);
        Assert.Empty((await stranger.GetFromJsonAsync<PluggySyncOverview[]>("/api/pluggy/status"))!);

        using var foreignRenewal = await PostAsync(stranger, attempts, new StartPluggyConnection(firstSource));
        Assert.Equal(HttpStatusCode.NotFound, foreignRenewal.StatusCode);
        // Fechar o widget omite o callback de conclusão. A leitura agendada precisa continuar.
        await StartAsync(firstSource);
        await InWorkspaceAsync(factory, owner.Workspace.Id, services => services.GetRequiredService<AppDbContext>()
            .PluggyConnections.Where(c => c.SourceId == firstSource).ExecuteUpdateAsync(u =>
                u.SetProperty(c => c.NextAttemptAt, DateTimeOffset.UtcNow)));
        Assert.True(await worker.ProcessNextAsync(default));
        Assert.Equal(BankConnectionStatus.Ready, (await browser.GetFromJsonAsync<PluggySyncOverview[]>("/api/pluggy/status"))!
            .Single(c => c.SourceId == firstSource).Status);
        var oldAttempt = await StartAsync(firstSource);
        using var disconnected = await PostAsync(browser, $"/api/pluggy/connections/{firstSource}/disconnect", new { });
        Assert.Equal(HttpStatusCode.NoContent, disconnected.StatusCode);
        using var staleAttempt = await CompleteAsync(browser, oldAttempt, firstItem);
        Assert.Equal(HttpStatusCode.NotFound, staleAttempt.StatusCode);
        var previousEntries = await InWorkspaceAsync(factory, owner.Workspace.Id, services =>
            services.GetRequiredService<AppDbContext>().PersonalTransactions.OrderBy(t => t.Id).Select(t => t.Id).ToArrayAsync());
        provider.State[firstItem] = "LOGIN_ERROR";
        var renewal = await StartAsync(firstSource);
        Assert.Equal(firstItem, renewal.ItemId);
        Assert.Equal(firstItem, provider.LastTokenTarget);
        using var wrongTarget = await CompleteAsync(browser, renewal, secondItem);
        Assert.Equal(HttpStatusCode.Conflict, wrongTarget.StatusCode);
        provider.State[firstItem] = "UPDATED";
        using var staleRead = await CompleteAsync(browser, renewal);
        Assert.Equal(HttpStatusCode.Conflict, staleRead.StatusCode);
        provider.LastUpdatedAt[firstItem] = null;
        using var missingRead = await CompleteAsync(browser, renewal, firstItem);
        Assert.Equal(HttpStatusCode.Conflict, missingRead.StatusCode);
        provider.LastUpdatedAt[firstItem] = DateTimeOffset.UtcNow;
        using var renewed = await CompleteAsync(browser, renewal);
        renewed.EnsureSuccessStatusCode();
        Assert.Equal(firstSource, (await renewed.Content.ReadFromJsonAsync<PluggyLinkResult>())!.SourceId);
        var queued = (await browser.GetFromJsonAsync<PluggySyncOverview[]>("/api/pluggy/status"))!;
        Assert.Equal(untouched, Assert.Single(queued, entry => entry.SourceId == secondSource));
        Assert.Equal(BankConnectionStatus.Pending, Assert.Single(queued, entry => entry.SourceId == firstSource).Status);
        Assert.True(await worker.ProcessNextAsync(default));
        Assert.False(await worker.ProcessNextAsync(default));
        var accounts = await InWorkspaceAsync(factory, owner.Workspace.Id, services =>
            services.GetRequiredService<AppDbContext>().PersonalAccounts.OrderBy(a => a.Id).Select(a => a.Name).ToArrayAsync());
        Assert.Equal(accountLabels.Select(a => a.Name), accounts);
        var restoredEntries = await InWorkspaceAsync(factory, owner.Workspace.Id, services =>
            services.GetRequiredService<AppDbContext>().PersonalTransactions.OrderBy(t => t.Id).Select(t => t.Id).ToArrayAsync());
        Assert.Equal(previousEntries, restoredEntries);
    }

    [PostgresFact]
    public async Task OpenFinanceKeepsBanksIndependentAndRejectsAnUnmatchedSecondItemForTheSameBank()
    {
        using var provider = new ConnectProviderFixture(sandbox: false);
        using var transport = new HttpClient(provider, disposeHandler: false) { BaseAddress = new("https://api.pluggy.ai") };
        await using var factory = CreateFactory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("BankConnections:Profile", "Pluggy");
            builder.UseSetting("Pluggy:ClientId", Guid.NewGuid().ToString("N"));
            builder.UseSetting("Pluggy:ClientSecret", Guid.NewGuid().ToString("N"));
            builder.UseSetting("Pluggy:WebhookSecret", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
            builder.UseSetting("Pluggy:OpenFinanceConnectorIds:0", provider.FirstConnectorId.ToString());
            builder.UseSetting("Pluggy:OpenFinanceConnectorIds:1", provider.SecondConnectorId.ToString());
            builder.UseSetting("Pluggy:OAuthRedirectUri", "https://homologacao.example.test/imports");
            builder.ConfigureServices(services =>
            {
                services.Remove(services.Single(service => service.ServiceType == typeof(IHostedService) &&
                    service.ImplementationType == typeof(PluggySyncWorker)));
                services.AddScoped(registry => new PluggyClient(transport, registry.GetRequiredService<PluggyOptions>()));
            });
        });
        var (owner, _) = await CreateUsersAsync(factory);
        using var browser = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var ownerLogin = await TestSession.LoginAsync(browser, username: owner.Username);
        const string attempts = "/api/pluggy/connect/attempts";

        async Task<HttpStatusCode> ConnectAsync(int connectorId, string bank)
        {
            using var start = await PostAsync(browser, attempts, new StartPluggyConnection(null));
            start.EnsureSuccessStatusCode();
            var attempt = (await start.Content.ReadFromJsonAsync<PluggyConnectSession>())!;
            Assert.False(attempt.Sandbox);
            Guid itemId = provider.Authorize(attempt.AttemptId, connectorId, bank);
            using var finish = await PostAsync(browser, $"{attempts}/{attempt.AttemptId:D}/complete", new CompletePluggyConnection(itemId));
            return finish.StatusCode;
        }

        try
        {
            Assert.Equal(HttpStatusCode.OK, await ConnectAsync(provider.FirstConnectorId, "Banco regulado fictício A"));
            Assert.Equal(HttpStatusCode.OK, await ConnectAsync(provider.SecondConnectorId, "Banco regulado fictício B"));
            Assert.Equal(HttpStatusCode.Conflict, await ConnectAsync(provider.FirstConnectorId, "Banco regulado fictício A"));
            var connections = (await browser.GetFromJsonAsync<PluggySyncOverview[]>("/api/pluggy/status"))!;
            Assert.Equal(2, connections.Length);
            Assert.All(connections, connection => Assert.False(connection.Sandbox));
        }
        finally
        {
            await InWorkspaceAsync(factory, owner.Workspace.Id, services => services.GetRequiredService<AppDbContext>()
                .PluggyConnections.Where(connection => connection.WorkspaceId == owner.Workspace.Id).ExecuteDeleteAsync());
        }
    }

    [PostgresFact]
    public async Task PersonalOwnerLinksTwoBanksBehindOneProxyAndRenewsBySource()
    {
        using var provider = new ConnectProviderFixture(sandbox: false);
        using var transport = new HttpClient(provider, false) { BaseAddress = new("https://api.pluggy.ai") };
        var username = $"titular-{Guid.NewGuid():N}";
        await using var factory = CreateFactory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("BankConnections:Profile", "MeuPluggy");
            builder.UseSetting("Pluggy:ClientId", Guid.NewGuid().ToString());
            builder.UseSetting("Pluggy:ClientSecret", Guid.NewGuid().ToString());
            builder.ConfigureServices(services =>
            {
                services.Remove(services.Single(service => service.ImplementationType == typeof(PluggySyncWorker)));
                services.AddScoped(registry => new PluggyClient(transport, registry.GetRequiredService<PluggyOptions>()));
            });
        });
        var (_, stranger) = await CreateUsersAsync(factory);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var owner = TestSession.CreateUser(username);
            db.Users.Add(owner);
            await db.SaveChangesAsync();
            var settings = scope.ServiceProvider.GetRequiredService<BankConnectionSettings>();
            Assert.False(await PluggyPersonalAccess.AllowsAsync(db, settings, owner.Workspace.Id, default));
            Assert.Equal(1, await PluggyPersonalAccess.AssignAsync(db, settings with { OwnerUsername = username }, stranger.Username));
            Assert.Equal(0, await PluggyPersonalAccess.AssignAsync(db, settings, username));
            Assert.Equal(0, await PluggyPersonalAccess.AssignAsync(db, settings, username));
            Assert.Equal(1, await PluggyPersonalAccess.AssignAsync(db, settings, stranger.Username));
        }
        using var browser = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var other = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(browser, username: username);
        using var otherLogin = await TestSession.LoginAsync(other, username: stranger.Username);
        Guid Proxy() => provider.Authorize(Guid.NewGuid(), PluggyOptions.PersonalConnectorId, "MeuPluggy");
        var nubank = Proxy();
        var itau = Proxy();
        const string route = "/api/pluggy/personal";
        using var forbidden = await PostAsync(other, route, new PersonalBankLink(nubank, "260"));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var unidentified = await PostAsync(browser, route, new PersonalBankLink(nubank));
        Assert.Equal(HttpStatusCode.Conflict, unidentified.StatusCode);
        provider.ConflictingBanks = true;
        using var conflicting = await PostAsync(browser, route, new PersonalBankLink(nubank, "001"));
        Assert.Equal(HttpStatusCode.Conflict, conflicting.StatusCode);
        Assert.Empty((await browser.GetFromJsonAsync<PluggySyncOverview[]>("/api/pluggy/status"))!);
        provider.ConflictingBanks = false;
        using var first = await PostAsync(browser, route, new PersonalBankLink(nubank, "260"));
        first.EnsureSuccessStatusCode();
        var source = (await first.Content.ReadFromJsonAsync<PluggyLinkResult>())!.SourceId;
        using var second = await PostAsync(browser, route, new PersonalBankLink(itau, "341"));
        second.EnsureSuccessStatusCode();
        var worker = new PluggySyncWorker(factory.Services.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System, NullLogger<PluggySyncWorker>.Instance);
        Assert.True(await worker.ProcessNextAsync(default));
        Assert.True(await worker.ProcessNextAsync(default));
        var originalAccount = provider.Account(nubank);
        var originalMovement = provider.Movement(nubank);
        using var rotationScope = factory.Services.CreateScope();
        var rotationDb = rotationScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var accountIdBeforeRotation = await rotationDb.IngestionAccountLinks.Where(a => a.SourceId == source)
            .Select(a => a.AccountId).SingleAsync();
        var transactionBeforeRotation = await rotationDb.IngestionMovementReferences.Where(r => r.SourceId == source)
            .Select(r => r.TransactionId).SingleAsync();
        Assert.NotNull(transactionBeforeRotation);
        provider.Rotate(nubank);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.PluggyConnections.Where(c => c.SourceId == source).ExecuteUpdateAsync(u =>
                u.SetProperty(c => c.NextAttemptAt, DateTimeOffset.UtcNow));
            Assert.True(await worker.ProcessNextAsync(default));
            Assert.Equal(PluggySyncStatus.AwaitingReconciliation, await db.PluggyConnections
                .Where(c => c.SourceId == source).Select(c => c.Status).SingleAsync());
            Assert.False(await worker.ProcessNextAsync(default));
            Assert.Single(await db.IngestionAccountLinks.Where(a => a.SourceId == source).ToListAsync());
            Assert.Single(await db.IngestionMovementReferences.Where(a => a.SourceId == source).ToListAsync());
        }
        using var rotated = await PostAsync(browser, route, new PersonalBankLink(nubank, "260", source));
        Assert.Equal(HttpStatusCode.Conflict, rotated.StatusCode);
        var rotation = new PluggyAccountAlias(provider.Account(nubank), originalAccount,
            new() { [provider.Movement(nubank)] = originalMovement });
        using var resumed = await PostAsync(browser, route, new PersonalBankLink(nubank, "260", source, [rotation]));
        resumed.EnsureSuccessStatusCode();
        Assert.True(await worker.ProcessNextAsync(default));
        var preservedAccount = await rotationDb.IngestionAccountLinks.AsNoTracking().SingleAsync(a => a.SourceId == source);
        var preservedMovement = await rotationDb.IngestionMovementReferences.AsNoTracking().SingleAsync(r => r.SourceId == source);
        Assert.Equal(accountIdBeforeRotation, preservedAccount.AccountId);
        Assert.Equal(originalAccount.ToString("D"), preservedAccount.ExternalAccountRef);
        Assert.Equal(transactionBeforeRotation, preservedMovement.TransactionId);
        Assert.Equal(originalMovement.ToString("D"), preservedMovement.ExternalMovementRef);
        var replacement = Proxy();
        using var duplicate = await PostAsync(browser, route, new PersonalBankLink(replacement, "260"));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var unmatched = await PostAsync(browser, route, new PersonalBankLink(replacement, "260", source));
        Assert.Equal(HttpStatusCode.Conflict, unmatched.StatusCode);
        var mapping = new PluggyAccountAlias(provider.Account(replacement), originalAccount,
            new() { [provider.Movement(replacement)] = originalMovement });
        using var renewed = await PostAsync(browser, route, new PersonalBankLink(replacement, "260", source, [mapping]));
        renewed.EnsureSuccessStatusCode();
        Assert.Equal(source, (await renewed.Content.ReadFromJsonAsync<PluggyLinkResult>())!.SourceId);
        Assert.True(await worker.ProcessNextAsync(default));
        var statuses = (await browser.GetFromJsonAsync<PluggySyncOverview[]>("/api/pluggy/status"))!;
        Assert.Equal(2, statuses.Length);
        Assert.All(statuses, status => Assert.Equal(BankConnectionStatus.Ready, status.Status));
        provider.HistoricalMovement = Guid.NewGuid();
        using var expanded = await PostAsync(browser, route, new PersonalBankLink(replacement, "260", source));
        expanded.EnsureSuccessStatusCode();
        Assert.True(await worker.ProcessNextAsync(default));
        var oldMovement = provider.HistoricalMovement.Value;
        using var scopeAfter = factory.Services.CreateScope();
        var after = scopeAfter.ServiceProvider.GetRequiredService<AppDbContext>();
        var before = await after.IngestionMovementReferences.Where(r => r.SourceId == source)
            .ToDictionaryAsync(r => r.ExternalMovementRef, r => r.TransactionId);
        Assert.Equal(2, before.Count);
        Assert.All(before.Values, id => Assert.NotNull(id));
        var newMovement = Guid.NewGuid();
        provider.HistoricalMovement = null;
        provider.NewMovement = newMovement;
        using var undecided = await PostAsync(browser, route, new PersonalBankLink(replacement, "260", source));
        Assert.Equal(HttpStatusCode.Conflict, undecided.StatusCode);
        var accountReview = new PluggyAccountAlias(provider.Account(replacement), originalAccount, null,
            new([oldMovement], [newMovement]));
        var invalid = accountReview with { Window = new([originalMovement], [newMovement]) };
        using var stale = await PostAsync(browser, route, new PersonalBankLink(replacement, "260", source, [invalid]));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var verified = await PostAsync(browser, route, new PersonalBankLink(replacement, "260", source, [accountReview]));
        verified.EnsureSuccessStatusCode();
        Assert.True(await worker.ProcessNextAsync(default));
        using var narrower = await PostAsync(browser, route, new PersonalBankLink(replacement, "260", source, [accountReview]));
        narrower.EnsureSuccessStatusCode();
        Assert.True(await worker.ProcessNextAsync(default));
        Assert.Single(await after.IngestionAccountLinks.Where(link => link.SourceId == source).ToListAsync());
        var final = await after.IngestionMovementReferences.Where(r => r.SourceId == source)
            .ToDictionaryAsync(r => r.ExternalMovementRef, r => r.TransactionId);
        Assert.Equal(3, final.Count);
        Assert.Equal(before[oldMovement.ToString("D")], final[oldMovement.ToString("D")]);
        Assert.Equal(before[originalMovement.ToString("D")], final[originalMovement.ToString("D")]);
        Assert.NotNull(final[newMovement.ToString("D")]);
        Assert.DoesNotContain(final[newMovement.ToString("D")], before.Values);

        async Task<PluggySyncStatus> RunScheduledReadAsync()
        {
            await after.PluggyConnections.Where(c => c.SourceId == source)
                .ExecuteUpdateAsync(u => u.SetProperty(c => c.NextAttemptAt, DateTimeOffset.UtcNow));
            Assert.True(await worker.ProcessNextAsync(default));
            return await after.PluggyConnections.Where(c => c.SourceId == source).Select(c => c.Status).SingleAsync();
        }

        // A segue fora da janela conferida. D chega junto de B e C.
        var following = Guid.NewGuid();
        provider.FollowingMovement = following;
        Assert.Equal(PluggySyncStatus.Ready, await RunScheduledReadAsync());
        Assert.Equal(PluggySyncStatus.Ready, await RunScheduledReadAsync());
        var withFollowing = await after.IngestionMovementReferences.Where(r => r.SourceId == source)
            .ToDictionaryAsync(r => r.ExternalMovementRef, r => r.TransactionId);
        Assert.Equal(4, withFollowing.Count);
        foreach (var entry in final) Assert.Equal(entry.Value, withFollowing[entry.Key]);
        Assert.NotNull(withFollowing[following.ToString("D")]);
        Assert.DoesNotContain(withFollowing[following.ToString("D")], final.Values);

        // C sai da janela e E aparece. A ausência de C ainda precisa de conferência.
        provider.NewMovement = Guid.NewGuid();
        Assert.Equal(PluggySyncStatus.AwaitingReconciliation, await RunScheduledReadAsync());
        Assert.Equal(4, await after.IngestionMovementReferences.CountAsync(r => r.SourceId == source));
        var workspaceId = await after.Users.Where(u => u.Username == username).Select(u => u.Workspace.Id).SingleAsync();
        await after.Set<PluggyPersonalAssignment>().Where(entry => entry.WorkspaceId == workspaceId).ExecuteDeleteAsync();
        var personalSettings = factory.Services.GetRequiredService<BankConnectionSettings>();
        Assert.Equal(1, await PluggyPersonalAccess.AssignAsync(after, personalSettings, stranger.Username));
        Assert.Equal(0, await PluggyPersonalAccess.AssignAsync(after, personalSettings, username));
        await after.PluggyConnections.Where(c => c.WorkspaceId == workspaceId).ExecuteDeleteAsync();
        await after.Set<PluggyPersonalAssignment>().Where(entry => entry.WorkspaceId == workspaceId).ExecuteDeleteAsync();
    }

    private sealed class ConnectProviderFixture(bool sandbox = true) : HttpMessageHandler
    {
        internal int FirstConnectorId { get; } = RandomNumberGenerator.GetInt32(100_000, 150_000);
        internal int SecondConnectorId { get; } = RandomNumberGenerator.GetInt32(150_000, 200_000);
        internal Guid LastTokenAttempt { get; private set; }
        internal Guid? LastTokenTarget { get; private set; }
        internal Dictionary<Guid, string> State { get; } = [];
        internal Dictionary<Guid, DateTimeOffset?> LastUpdatedAt { get; } = [];
        private readonly Dictionary<Guid, (Guid Attempt, int Connector, string Name, Guid Account)> items = [];

        internal Guid? NewMovement { get; set; }
        internal Guid? FollowingMovement { get; set; }
        internal Guid? HistoricalMovement { get; set; }
        internal bool ConflictingBanks { get; set; }
        internal void Rotate(Guid item)
        {
            var old = items[item];
            items[item] = (Guid.NewGuid(), old.Connector, old.Name, Guid.NewGuid());
        }
        internal Guid Account(Guid item) => items[item].Account;
        internal Guid Movement(Guid item) => items[item].Attempt;

        internal Guid Authorize(Guid attemptId, int connector, string name)
        {
            Guid itemId = Guid.NewGuid();
            items[itemId] = (attemptId, connector, name, Guid.NewGuid());
            State[itemId] = "UPDATED";
            LastUpdatedAt[itemId] = DateTimeOffset.UtcNow.AddMinutes(-1);
            return itemId;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            var query = QueryHelpers.ParseQuery(uri.Query);
            object response;
            switch (uri.AbsolutePath)
            {
                case "/auth":
                    response = new { apiKey = Guid.NewGuid().ToString("N") };
                    break;
                case "/connect_token":
                    using (var body = (await request.Content!.ReadFromJsonAsync<JsonDocument>(cancellationToken))!)
                    {
                        var options = body.RootElement.GetProperty("options");
                        Assert.True(options.GetProperty("avoidDuplicates").GetBoolean());
                        LastTokenAttempt = options.GetProperty("clientUserId").GetGuid();
                        LastTokenTarget = body.RootElement.TryGetProperty("itemId", out var target) ? target.GetGuid() : null;
                        Assert.Contains(LastTokenAttempt.ToString("D"), options.GetProperty("oauthRedirectUri").GetString());
                    }
                    response = new { accessToken = Guid.NewGuid().ToString("N") };
                    break;
                case "/accounts":
                    Guid owner = Guid.Parse(query["itemId"].ToString());
                    if (ConflictingBanks)
                    {
                        response = new { results = new[] { "260", "341" }.Select(code => new { id = Guid.NewGuid(),
                            itemId = owner, type = "BANK", bankData = new { transferNumber = code + "/1/1" } }) };
                        break;
                    }
                    response = new { results = new[] { new { id = items[owner].Account, itemId = owner, type = "BANK",
                        bankData = items[owner].Connector == PluggyOptions.PersonalConnectorId ? null : new { transferNumber = items[owner].Connector == FirstConnectorId ? "111/1/1" : "222/1/1" } } } };
                    break;
                case "/v2/transactions":
                    Guid accountId = Guid.Parse(query["accountId"].ToString());
                    var personal = items.Values.Where(i => i.Connector == PluggyOptions.PersonalConnectorId && i.Account == accountId);
                    var movements = personal.SelectMany(i => HistoricalMovement is Guid old
                        ? new[] { (old, "2024-01-01"), (i.Attempt, "2025-04-02") }
                        : new[] { (i.Attempt, "2025-04-02") });
                    if (NewMovement is Guid fresh) movements = movements.Append((fresh, "2025-05-21"));
                    if (FollowingMovement is Guid following) movements = movements.Append((following, "2025-06-04"));
                    response = new { results = movements.Select(m => new { id = m.Item1, accountId, date = m.Item2,
                        amount = -11m, description = "Compra fictícia pessoal", type = "DEBIT", currencyCode = "BRL" }) };
                    break;
                default:
                    if (!Guid.TryParse(uri.Segments.Last(), out Guid id) || !items.TryGetValue(id, out var item))
                        return new(HttpStatusCode.NotFound);
                    response = new
                    {
                        id, status = State[id], clientUserId = item.Attempt.ToString("D"), lastUpdatedAt = LastUpdatedAt[id],
                        connector = new { id = item.Connector, name = item.Name, isSandbox = sandbox, isOpenFinance = !sandbox }
                    };
                    break;
            }
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(response) };
        }
    }
}
