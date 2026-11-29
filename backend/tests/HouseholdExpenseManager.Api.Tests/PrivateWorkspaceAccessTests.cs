using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using HouseholdExpenseManager.Api.DTOs.Session.Response;
using HouseholdExpenseManager.Api.Tests.Fixtures;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace HouseholdExpenseManager.Api.Tests;

public sealed class PrivateWorkspaceAccessTests
{
    [Theory]
    [InlineData("/api/Account")]
    [InlineData("/api/Category")]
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
