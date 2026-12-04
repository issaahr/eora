using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Eora.Api.Data;
using Eora.Api.DTOs.CategoryLimit.Response;
using Microsoft.EntityFrameworkCore;
using Eora.Api.DTOs.Session.Response;
using Eora.Api.Tests.Fixtures;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace Eora.Api.Tests;

public sealed class PrivateWorkspaceAccessTests
{
    [Theory]
    [InlineData("Disabled", false, false)]
    [InlineData("Pluggy", true, false)]
    [InlineData("PluggySandbox", false, true)]
    public async Task LocalLedgerWorksAcrossBankConfigurations(string profile, bool unavailable, bool widget)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory(builder =>
        {
            builder.UseSetting("BankConnections:Profile", profile);
            builder.UseSetting("Pluggy:SandboxConnectorId", "901");
            foreach (string key in new[] { "ClientId", "ClientSecret", "WebhookSecret" })
                builder.UseSetting("Pluggy:" + key, Guid.NewGuid().ToString("N"));
            if (unavailable) builder.UseSetting("Pluggy:ClientId", "");
        });
        using HttpClient client = CreateClient(factory);
        using var login = await TestSession.LoginAsync(client);
        var session = await client.GetFromJsonAsync<SessionResponse>("/api/session");
        Assert.Equal(unavailable, session!.BankConfigurationUnavailable);
        Assert.Equal(widget, session.PluggyEnabled);
        using var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        int account = await CreateAsync(client, "/api/account", new { name = "Carteira fictícia" });
        await CreateAsync(client, "/api/transaction/manual-expense", new
        {
            accountId = account, description = "Despesa fictícia", amount = "2.50", transactionDate = "2026-11-01"
        });
        if (!widget)
        {
            using var token = await SendMutationAsync(client, HttpMethod.Post, "/api/pluggy/connect/attempts", new { });
            Assert.Equal(HttpStatusCode.NotFound, token.StatusCode);
        }
    }

    [Theory]
    [InlineData("/api/Account")]
    [InlineData("/api/Category")]
    [InlineData("/api/category-limits")]
    [InlineData("/api/category-limits/usage?month=2026-11-01")]
    [InlineData("/api/Person")]
    [InlineData("/api/Transaction")]
    [InlineData("/api/Transaction/history/paged?month=2026-11-01")]
    [InlineData("/api/Transaction/history/insights?month=2026-11-01")]
    public async Task FinancialEndpointsRequireASession(string path)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = CreateClient(factory);
        using HttpResponseMessage response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task APrincipalFromOutsideThePrivateSpaceIsForbidden()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory(builder =>
            builder.ConfigureServices(services => services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = ExternalPrincipalHandler.SchemeName;
                options.DefaultForbidScheme = ExternalPrincipalHandler.SchemeName;
            }).AddScheme<AuthenticationSchemeOptions, ExternalPrincipalHandler>(ExternalPrincipalHandler.SchemeName, _ => { })));
        using HttpClient client = CreateClient(factory);
        using HttpResponseMessage response = await client.GetAsync("/api/Account");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SuccessfulLoginUsesSecureCookieAndLogoutRevokesIt()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = CreateClient(factory);
        using HttpResponseMessage login = await TestSession.LoginAsync(client);
        string sessionCookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), value => value.StartsWith("eora.session="));
        Assert.Contains("httponly", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("expires=", sessionCookie, StringComparison.OrdinalIgnoreCase);
        SessionResponse? session = await client.GetFromJsonAsync<SessionResponse>("/api/session");
        Assert.Equal(TestSession.Username, session?.Username);
        Assert.InRange(session!.ExpiresAt, DateTimeOffset.UtcNow.AddDays(30).AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(30).AddMinutes(1));

        using HttpRequestMessage logout = new(HttpMethod.Post, "/api/session/logout");
        logout.Headers.Add("X-CSRF-Token", await TestSession.GetCsrfAsync(client));
        using HttpResponseMessage loggedOut = await client.SendAsync(logout);
        Assert.Equal(HttpStatusCode.NoContent, loggedOut.StatusCode);

        using HttpClient replay = factory.CreateClient(new() { BaseAddress = new("https://localhost"), HandleCookies = false });
        using HttpRequestMessage request = new(HttpMethod.Get, "/api/session");
        request.Headers.Add("Cookie", sessionCookie.Split(';')[0]);
        using HttpResponseMessage revoked = await replay.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    [Fact]
    public async Task ExpiredSessionIsRejected()
    {
        AdjustableClock clock = new();
        await using WebApplicationFactory<Program> factory = CreateFactory(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
        }));
        using HttpClient client = CreateClient(factory);
        using HttpResponseMessage login = await TestSession.LoginAsync(client);
        clock.Advance(TimeSpan.FromDays(31));
        using HttpResponseMessage response = await client.GetAsync("/api/session");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task LoginAndPrivateMutationsRequireTheCsrfTokenForTheCurrentIdentity()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = CreateClient(factory);
        using HttpResponseMessage missingLoginToken = await client.PostAsJsonAsync("/api/session/login", new { });
        Assert.Equal(HttpStatusCode.BadRequest, missingLoginToken.StatusCode);
        string anonymousToken = await TestSession.GetCsrfAsync(client);
        using HttpResponseMessage login = await TestSession.LoginAsync(client, anonymousToken);

        using HttpRequestMessage write = new(HttpMethod.Post, "/api/Account") { Content = JsonContent.Create(new { name = "Conta fictícia" }) };
        write.Headers.Add("X-CSRF-Token", anonymousToken);
        using HttpResponseMessage invalid = await client.SendAsync(write);
        using HttpResponseMessage missing = await client.PostAsync("/api/session/logout", null);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(TestSession.Username, (await client.GetFromJsonAsync<SessionResponse>("/api/session"))?.Username);
    }

    [Fact]
    public async Task LoginAttemptsUseTheirOwnRateLimit()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory(builder =>
            builder.UseSetting("Security:RequestLimits:LoginAttemptsPerWindow", "2"));
        using HttpClient client = CreateClient(factory);
        string token = await TestSession.GetCsrfAsync(client);
        using HttpResponseMessage first = await TestSession.LoginAsync(client, token, valid: false);
        using HttpResponseMessage second = await TestSession.LoginAsync(client, token, valid: false);

        using HttpRequestMessage request = new(HttpMethod.Post, "/api/session/login") { Content = JsonContent.Create(new { }) };
        request.Headers.Add("X-CSRF-Token", token);
        using HttpResponseMessage blocked = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.True(blocked.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.NotEmpty(await TestSession.GetCsrfAsync(client));
    }

    [Fact]
    public async Task TwoUsersKeepTheirHistoryCategoriesAndManualReceiptsSeparate()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient first = CreateClient(factory);
        using HttpClient second = CreateClient(factory);
        using HttpResponseMessage firstLogin = await TestSession.LoginAsync(first);
        using HttpResponseMessage secondLogin = await TestSession.LoginAsync(second, username: TestSession.OtherUsername);
        int firstAccount = await CreateAsync(first, "/api/account", new { name = "Carteira A" });
        int secondAccount = await CreateAsync(second, "/api/account", new { name = "Carteira B" });
        int firstCategory = await CreateAsync(first, "/api/category", new { name = "Mercado" });
        int secondCategory = await CreateAsync(second, "/api/category", new { name = "Mercado" });

        Guid key = Guid.NewGuid();
        DateOnly month = new(2026, 11, 1);
        object Expense(int accountId, decimal amount) =>
            new { accountId, amount, description = "Compra fictícia", transactionDate = month };
        int firstExpense = await CreateAsync(first, "/api/transaction/manual-expense", Expense(firstAccount, 12), key);
        int secondExpense = await CreateAsync(second, "/api/transaction/manual-expense", Expense(secondAccount, 30), key);
        Assert.NotEqual(firstExpense, secondExpense);

        using HttpResponseMessage foreignCategory = await SendMutationAsync(first, HttpMethod.Put,
            $"/api/transaction/{firstExpense}/category", new { categoryId = secondCategory });
        using HttpResponseMessage ownCategory = await SendMutationAsync(first, HttpMethod.Put,
            $"/api/transaction/{firstExpense}/category", new { categoryId = firstCategory });
        using HttpResponseMessage foreignDelete = await SendMutationAsync(second, HttpMethod.Delete,
            $"/api/transaction/manual-expense/{firstExpense}");
        using HttpResponseMessage foreignAccount = await SendMutationAsync(second, HttpMethod.Post,
            "/api/transaction/manual-expense", Expense(firstAccount, 5));
        using HttpResponseMessage crossTransfer = await SendMutationAsync(first, HttpMethod.Post,
            "/api/transaction/manual-transfer", new
            {
                accountId = firstAccount, destinationAccountId = secondAccount, amount = 5,
                description = "Transferência fictícia", transactionDate = month
            });

        Assert.Equal(HttpStatusCode.NotFound, foreignCategory.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ownCategory.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignDelete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignAccount.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossTransfer.StatusCode);
        Assert.Equal(firstAccount, Assert.Single((await first.GetFromJsonAsync<JsonElement[]>("/api/account"))!).GetProperty("id").GetInt32());
        Assert.Equal(secondCategory, Assert.Single((await second.GetFromJsonAsync<JsonElement[]>("/api/category"))!).GetProperty("id").GetInt32());
        const string history = "/api/transaction/history/paged?month=2026-11-01";
        JsonElement firstHistory = await first.GetFromJsonAsync<JsonElement>(history);
        JsonElement secondHistory = await second.GetFromJsonAsync<JsonElement>(history);
        Assert.Equal("12.00", firstHistory.GetProperty("expenseDecimal").GetString());
        Assert.Equal("30.00", secondHistory.GetProperty("expenseDecimal").GetString());
        Assert.Equal(0, (await first.GetFromJsonAsync<JsonElement>(
            $"{history}&accountId={secondAccount}")).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task DisablingAnAccountBlocksItsExistingBrowserSessionsOnly()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient first = CreateClient(factory);
        using HttpClient second = CreateClient(factory);
        using HttpResponseMessage firstLogin = await TestSession.LoginAsync(first);
        using HttpResponseMessage secondLogin = await TestSession.LoginAsync(second, username: TestSession.OtherUsername);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await database.Users.SingleAsync(user => user.Username == TestSession.Username);
        user.IsEnabled = false;
        await database.SaveChangesAsync();

        using HttpResponseMessage disabled = await first.GetAsync("/api/session");
        using HttpResponseMessage unaffected = await second.GetAsync("/api/session");
        Assert.Equal(HttpStatusCode.Unauthorized, disabled.StatusCode);
        Assert.Equal(HttpStatusCode.OK, unaffected.StatusCode);
    }

    [Fact]
    public async Task CategoryLimitsKeepTheirPrecisionAndCannotCrossWorkspaces()
    {
        const string path = "/api/category-limits";
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient first = CreateClient(factory);
        using HttpClient second = CreateClient(factory);
        using HttpResponseMessage firstLogin = await TestSession.LoginAsync(first);
        using HttpResponseMessage secondLogin = await TestSession.LoginAsync(second, username: TestSession.OtherUsername);
        int firstCategory = await CreateAsync(first, "/api/category", new { name = "Mercado" });
        int secondCategory = await CreateAsync(second, "/api/category", new { name = "Mercado" });

        using HttpResponseMessage missingCsrf = await first.PostAsJsonAsync(path,
            new { categoryId = firstCategory, amount = "100.00" });
        Assert.Equal(HttpStatusCode.BadRequest, missingCsrf.StatusCode);
        using HttpResponseMessage invalid = await SendMutationAsync(first, HttpMethod.Post, path,
            new { categoryId = firstCategory, amount = "19.001" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using HttpResponseMessage foreignCreate = await SendMutationAsync(second, HttpMethod.Post, path,
            new { categoryId = firstCategory, amount = "100.00" });
        Assert.Equal(HttpStatusCode.NotFound, foreignCreate.StatusCode);
        Assert.Empty((await first.GetFromJsonAsync<CategoryLimitResponse[]>(path))!);

        using HttpResponseMessage firstCreated = await SendMutationAsync(first, HttpMethod.Post, path,
            new { categoryId = firstCategory, amount = "9999999999999999.99" });
        string firstLimit = $"{path}/{firstCategory}";
        Assert.Equal(HttpStatusCode.Created, firstCreated.StatusCode);
        Assert.Equal(firstLimit, firstCreated.Headers.Location?.AbsolutePath);
        var created = Assert.IsType<CategoryLimitResponse>(await firstCreated.Content.ReadFromJsonAsync<CategoryLimitResponse>());
        Assert.NotEqual(Guid.Empty, created.Version);
        Assert.Equal(new CategoryLimitResponse(firstCategory, "Mercado", "9999999999999999.99", created.Version),
            await first.GetFromJsonAsync<CategoryLimitResponse>(firstLimit));
        using HttpResponseMessage secondCreated = await SendMutationAsync(second, HttpMethod.Post, path,
            new { categoryId = secondCategory, amount = 100m });
        Assert.Equal(HttpStatusCode.Created, secondCreated.StatusCode);
        Assert.Equal(secondCategory,
            Assert.Single((await second.GetFromJsonAsync<CategoryLimitResponse[]>(path))!).CategoryId);
        using HttpResponseMessage missingMonth = await second.GetAsync(path + "/usage");
        using HttpResponseMessage notFirstDay = await second.GetAsync(path + "/usage?month=2026-11-02");
        Assert.Equal(HttpStatusCode.BadRequest, missingMonth.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, notFirstDay.StatusCode);
        CategoryLimitUsageResponse? usage = await second.GetFromJsonAsync<CategoryLimitUsageResponse>(
            path + "/usage?month=2026-11-01");
        var secondLimit = Assert.IsType<CategoryLimitResponse>(await secondCreated.Content.ReadFromJsonAsync<CategoryLimitResponse>());
        Assert.Equal(new CategoryLimitUsageItemResponse(
            secondCategory, "Mercado", "100.00", "0.00", "100.00", "0.00", secondLimit.Version),
            Assert.Single(Assert.IsType<CategoryLimitUsageResponse>(usage).Items));

        using HttpResponseMessage foreignGet = await second.GetAsync(firstLimit);
        using HttpResponseMessage foreignEdit = await SendMutationAsync(second, HttpMethod.Put, firstLimit,
            new { amount = "1.00" }, categoryLimitVersion: created.Version);
        using HttpResponseMessage foreignDelete = await SendMutationAsync(second, HttpMethod.Delete, firstLimit,
            categoryLimitVersion: created.Version);
        Assert.Equal(HttpStatusCode.NotFound, foreignGet.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignEdit.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignDelete.StatusCode);

        using HttpResponseMessage missingVersion = await SendMutationAsync(first, HttpMethod.Delete, firstLimit);
        Assert.Equal(HttpStatusCode.BadRequest, missingVersion.StatusCode);
        using HttpResponseMessage updated = await SendMutationAsync(first, HttpMethod.Put, firstLimit,
            new { amount = "550.75" }, categoryLimitVersion: created.Version);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var current = Assert.IsType<CategoryLimitResponse>(await updated.Content.ReadFromJsonAsync<CategoryLimitResponse>());
        Assert.Equal("550.75", current.AmountDecimal);
        Assert.NotEqual(created.Version, current.Version);
        using HttpResponseMessage staleEdit = await SendMutationAsync(first, HttpMethod.Put, firstLimit,
            new { amount = "450.00" }, categoryLimitVersion: created.Version);
        using HttpResponseMessage staleDelete = await SendMutationAsync(first, HttpMethod.Delete, firstLimit,
            categoryLimitVersion: created.Version);
        Assert.Equal(HttpStatusCode.Conflict, staleEdit.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, staleDelete.StatusCode);
        using HttpResponseMessage deleted = await SendMutationAsync(first, HttpMethod.Delete, firstLimit,
            categoryLimitVersion: current.Version);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Empty((await first.GetFromJsonAsync<CategoryLimitResponse[]>(path))!);
        Assert.Equal(firstCategory,
            Assert.Single((await first.GetFromJsonAsync<JsonElement[]>("/api/category"))!).GetProperty("id").GetInt32());
        Assert.Equal("100.00", Assert.Single((await second.GetFromJsonAsync<CategoryLimitResponse[]>(path))!).AmountDecimal);
    }

    private static async Task<int> CreateAsync(HttpClient client, string path, object body, Guid? key = null)
    {
        using HttpResponseMessage response = await SendMutationAsync(client, HttpMethod.Post, path, body, key);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private static async Task<HttpResponseMessage> SendMutationAsync(
        HttpClient client, HttpMethod method, string path, object? body = null, Guid? key = null,
        Guid? categoryLimitVersion = null)
    {
        using HttpRequestMessage request = new(method, path);
        request.Headers.Add("X-CSRF-Token", await TestSession.GetCsrfAsync(client));
        if (key is { } idempotencyKey) request.Headers.Add("Idempotency-Key", idempotencyKey.ToString("D"));
        if (method == HttpMethod.Put || method == HttpMethod.Delete)
            request.Headers.Add("X-Transaction-Version", "0");
        if (categoryLimitVersion is Guid version) request.Headers.Add("X-Category-Limit-Version", version.ToString("D"));
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    private static WebApplicationFactory<Program> CreateFactory(Action<IWebHostBuilder>? configure = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            TestSession.Configure(builder);
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=hem09_test");
            configure?.Invoke(builder);
        });

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new() { BaseAddress = new("https://localhost"), AllowAutoRedirect = false });

    private sealed class AdjustableClock : TimeProvider
    {
        private DateTimeOffset current = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => current;

        public void Advance(TimeSpan interval) => current += interval;
    }

    private sealed class ExternalPrincipalHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "ExternalTest";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            ClaimsIdentity identity = new([new Claim(ClaimTypes.NameIdentifier, "different-subject")], SchemeName);
            AuthenticationTicket ticket = new(new ClaimsPrincipal(identity), SchemeName);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
