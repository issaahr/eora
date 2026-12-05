using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Eora.Api.DTOs.Account.Request;
using Eora.Api.DTOs.Account.Response;
using Eora.Api.Services.Interfaces;
using Eora.Api.Tests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Eora.Api.Tests;

public sealed class ApiHardeningTests
{
    private const string FrontendOrigin = "https://eora.example.test";
    private const string FinancialMarker = "DADO-FINANCEIRO-FICTICIO-HEM08";

    [Theory]
    [InlineData(FrontendOrigin, true, null)]
    [InlineData("https://outra-origem.example.test", false, null)]
    [InlineData("https://localhost:8443", true, "https://localhost:8443")]
    [InlineData(FrontendOrigin, false, "https://localhost:8443")]
    [InlineData("http://127.0.0.1:5173", false, "https://localhost:8443")]
    public async Task CorsPreflightAllowsOnlyTheConfiguredOrigin(string origin, bool allowed, string? productionOrigin)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory(builder =>
        {
            if (productionOrigin is null) return;
            builder.UseSetting("Security:Production:AllowedOrigins:0", productionOrigin);
            builder.UseSetting("Security:AllowedOrigins:1", "http://127.0.0.1:5173");
        });
        using HttpClient client = CreateClient(factory);
        using HttpRequestMessage request = new(HttpMethod.Options, "/api/Transaction/manual-expense/1");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "PUT");
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-transaction-version,idempotency-key,x-csrf-token");

        using HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(allowed, response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins));
        if (allowed)
        {
            Assert.Equal(origin, Assert.Single(origins!));
            string headers = string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers"));
            Assert.Contains("X-Transaction-Version", headers, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Idempotency-Key", headers, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("X-CSRF-Token", headers, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("true", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials")));
        }
    }

    [Fact]
    public async Task OversizedJsonReturnsProblemDetailsBeforeReachingTheDatabase()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = CreateClient(factory);

        using StringContent body = new(JsonSerializer.Serialize(new { name = new string('x', 2048) }), Encoding.UTF8, "application/json");
        Assert.True(body.Headers.ContentLength > 1024);

        using HttpResponseMessage response = await client.PostAsync("/api/Account", body);

        await AssertProblemAsync(response, HttpStatusCode.RequestEntityTooLarge, "O corpo da requisição excede o limite.");
    }

    [Fact]
    public async Task SeparateReadAndWriteWindowsReturnRetryAfter()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = CreateClient(factory);

        using HttpResponseMessage firstRead = await client.GetAsync("/api/Transaction/history/paged");
        using HttpResponseMessage secondRead = await client.GetAsync("/api/Transaction/history/paged");
        using HttpResponseMessage firstWrite = await client.PostAsJsonAsync("/api/Account", new { name = "" });
        using HttpRequestMessage write = new(HttpMethod.Post, "/api/Account") { Content = JsonContent.Create(new { name = "" }) };
        write.Headers.Add("Origin", FrontendOrigin);
        using HttpResponseMessage secondWrite = await client.SendAsync(write);

        await AssertProblemAsync(firstRead, HttpStatusCode.Unauthorized, "Autenticação necessária.");
        await AssertProblemAsync(firstWrite, HttpStatusCode.Unauthorized, "Autenticação necessária.");
        await AssertProblemAsync(secondRead, HttpStatusCode.TooManyRequests, "Limite de requisições atingido.");
        await AssertProblemAsync(secondWrite, HttpStatusCode.TooManyRequests, "Limite de requisições atingido.");
        Assert.True(secondRead.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.True(secondWrite.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Contains("Retry-After", secondWrite.Headers.GetValues("Access-Control-Expose-Headers"));
    }

    [Fact]
    public async Task EmptyApiErrorsReturnProblemDetailsWithoutOverwritingProtocolHeaders()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory(builder =>
            builder.UseSetting("Security:RequestLimits:ReadsPerWindow", "5"));
        using HttpClient client = CreateClient(factory);
        using HttpResponseMessage login = await TestSession.LoginAsync(client);
        using HttpResponseMessage missing = await client.GetAsync("/api/rota-inexistente");
        using HttpResponseMessage wrongMethod = await client.PatchAsync("/api/Account", null);

        await AssertProblemAsync(missing, HttpStatusCode.NotFound, "Recurso não encontrado.");
        await AssertProblemAsync(wrongMethod, HttpStatusCode.MethodNotAllowed, "Método não permitido.");
        Assert.Contains("GET", wrongMethod.Content.Headers.Allow);
    }

    [Fact]
    public async Task ValidationAndCsrfErrorsReturnLocalizedProblemDetails()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory(builder =>
            builder.UseSetting("Security:RequestLimits:WritesPerWindow", "4"));
        using HttpClient client = CreateClient(factory);
        string csrf = await TestSession.GetCsrfAsync(client);

        using HttpResponseMessage missingToken = await client.PostAsJsonAsync("/api/session/login", new { });
        await AssertProblemAsync(missingToken, HttpStatusCode.BadRequest, "Token CSRF ausente ou inválido.");

        client.DefaultRequestHeaders.Add("X-CSRF-Token", csrf);
        using HttpResponseMessage invalidJson = await client.PostAsync("/api/session/login",
            new StringContent("{\"username\":" + FinancialMarker + "}", Encoding.UTF8, "application/json"));
        await AssertProblemAsync(invalidJson, HttpStatusCode.BadRequest, "Confira os campos informados.");
        string invalidBody = await invalidJson.Content.ReadAsStringAsync();
        Assert.DoesNotContain(FinancialMarker, invalidBody);
        Assert.DoesNotContain("The request field is required", invalidBody);
        Assert.Contains("O valor informado", invalidBody);

        using HttpResponseMessage invalidFields = await client.PostAsJsonAsync("/api/session/login",
            new { username = "", password = "" });
        await AssertProblemAsync(invalidFields, HttpStatusCode.BadRequest, "Confira os campos informados.");
        using JsonDocument validation = JsonDocument.Parse(await invalidFields.Content.ReadAsStringAsync());
        var messages = validation.RootElement.GetProperty("errors").EnumerateObject()
            .SelectMany(field => field.Value.EnumerateArray())
            .Select(message => message.GetString());
        Assert.Contains("Informe o usuário.", messages);

        using HttpResponseMessage invalidCredentials = await TestSession.LoginAsync(client, csrf, valid: false);
        await AssertProblemAsync(invalidCredentials, HttpStatusCode.Unauthorized, "Usuário ou senha inválidos.");

        using HttpResponseMessage unsupportedType = await client.PostAsync("/api/session/login",
            new StringContent("entrada de teste", Encoding.UTF8, "text/plain"));
        await AssertProblemAsync(unsupportedType, HttpStatusCode.UnsupportedMediaType, "Tipo de conteúdo não suportado.");
    }

    [Fact]
    public async Task ProductionRequiresHttpsAndOmitsSwagger()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory(builder =>
            builder.UseSetting("Security:RequestLimits:ReadsPerWindow", "3"));
        using HttpClient client = CreateClient(factory);
        using HttpResponseMessage response = await client.GetAsync("http://localhost/api/Account");
        using HttpResponseMessage login = await TestSession.LoginAsync(client);
        string sessionCookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), value => value.StartsWith("eora.session="));
        using HttpRequestMessage swaggerRequest = new(HttpMethod.Get, "/swagger/v1/swagger.json");
        swaggerRequest.Headers.Add("Cookie", sessionCookie.Split(';')[0]);
        using HttpResponseMessage swagger = await client.SendAsync(swaggerRequest);

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal("https://localhost/api/Account", response.Headers.Location?.AbsoluteUri);
        Assert.Equal(HttpStatusCode.NotFound, swagger.StatusCode);
    }

    [Theory]
    [InlineData("192.0.2.10", true)]
    [InlineData("192.0.2.11", false)]
    public async Task ForwardedSchemeIsUsedOnlyFromAnExplicitlyTrustedProxy(string peer, bool trusted)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory(builder =>
            builder.UseSetting("Security:TrustedProxies:0", "192.0.2.10"));

        var response = await factory.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(peer);
            context.Request.Scheme = "http";
            context.Request.Host = new("localhost");
            context.Request.Method = "GET";
            context.Request.Path = "/api/Transaction/history/paged";
            context.Request.Headers["X-Forwarded-For"] = "198.51.100.2";
            context.Request.Headers["X-Forwarded-Proto"] = "https";
        });

        Assert.Equal(trusted ? 401 : 307, response.Response.StatusCode);
    }

    [Fact]
    public async Task InternalErrorsKeepSensitiveDetailsOutOfResponsesAndLogs()
    {
        using RecordingLoggerProvider logger = new();
        await using WebApplicationFactory<Program> factory = CreateFactory(builder =>
        {
            builder.UseSetting("Security:RequestLimits:ReadsPerWindow", "3");
            builder.ConfigureLogging(logging => logging.AddProvider(logger));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IAccountService>();
                services.AddSingleton<IAccountService>(new FailingAccountService());
            });
        });
        using HttpClient client = CreateClient(factory);
        using HttpResponseMessage login = await TestSession.LoginAsync(client);
        using HttpResponseMessage response = await client.GetAsync($"/api/Account?description={FinancialMarker}");

        string traceId = await AssertProblemAsync(response, HttpStatusCode.InternalServerError, "Erro interno do servidor.");
        Assert.DoesNotContain(FinancialMarker, await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain(logger.Messages, message => message.Contains(FinancialMarker, StringComparison.Ordinal));
        Assert.Contains(logger.Messages, message => message.Contains(traceId, StringComparison.Ordinal));
    }

    [Fact]
    public async Task PublicSwaggerInProductionDescribesCsrfAndKeepsLedgerPrivate()
    {
        using var factory = CreateFactory(builder => builder.UseSetting("Swagger:Enabled", "true"));
        using HttpClient client = CreateClient(factory);
        using HttpResponseMessage ui = await client.GetAsync("/swagger/index.html");
        ui.EnsureSuccessStatusCode();

        using JsonDocument spec = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json"));
        JsonElement paths = spec.RootElement.GetProperty("paths");
        JsonElement login = paths.GetProperty("/api/session/login").GetProperty("post");
        Assert.Contains(login.GetProperty("parameters").EnumerateArray(), parameter =>
            parameter.GetProperty("name").GetString() == "X-CSRF-Token" && parameter.GetProperty("required").GetBoolean());

        using HttpResponseMessage response = await client.GetAsync("/api/account");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task<string> AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string title)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((int)status, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(title, problem.RootElement.GetProperty("title").GetString());
        Assert.Equal(response.RequestMessage!.RequestUri!.AbsolutePath, problem.RootElement.GetProperty("instance").GetString());
        string? traceId = problem.RootElement.GetProperty("traceId").GetString();
        Assert.False(string.IsNullOrEmpty(traceId));
        return traceId!;
    }

    private static WebApplicationFactory<Program> CreateFactory(Action<IWebHostBuilder>? configure = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            TestSession.Configure(builder);
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=hem08_test");
            builder.UseSetting("Security:AllowedOrigins:0", FrontendOrigin);
            builder.UseSetting("Security:RequestLimits:MaxBodyBytes", "1024");
            builder.UseSetting("Security:RequestLimits:ReadsPerWindow", "1");
            builder.UseSetting("Security:RequestLimits:WritesPerWindow", "1");
            configure?.Invoke(builder);
        });

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new() { BaseAddress = new("https://localhost"), AllowAutoRedirect = false });

    private sealed class FailingAccountService : IAccountService
    {
        public Task<IReadOnlyList<AccountResponse>> GetAllAsync(CancellationToken cancellationToken) =>
            throw new InvalidOperationException(FinancialMarker);

        public Task<AccountResponse> CreateAsync(CreateAccountRequest request, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class RecordingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public ILogger CreateLogger(string categoryName) => new RecordingLogger(Messages);

        public void Dispose() { }
    }

    private sealed class RecordingLogger(ConcurrentQueue<string> messages) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            messages.Enqueue(formatter(state, exception));
            if (exception is not null)
            {
                messages.Enqueue(exception.ToString());
            }
        }
    }
}
