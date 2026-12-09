using Eora.Api.Configuration;
using System.Security.Claims;
using FluentValidation;
using FluentValidation.AspNetCore;
using Eora.Api.Adapters.Demo;
using Eora.Api.Adapters.Pluggy;
using Eora.Api.Adapters.Spreadsheets;
using Eora.Api.Data;
using Eora.Api.Data.Ingestion;
using Eora.Api.Middlewares;
using Eora.Api.Services;
using Eora.Api.Services.Interfaces;
using Eora.Api.Security;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;

bool migrateDatabase = args is ["--migrate"];
bool auditSandbox = args is ["--audit-sandbox-cards"];
bool provisionUser = args is ["--create-user", _];
bool assignPersonal = args is ["--assign-personal-workspace", _];
bool linkPluggy = args is ["--link-pluggy", _, _];
WebApplicationBuilder builder = WebApplication.CreateBuilder(migrateDatabase || assignPersonal || provisionUser || linkPluggy || auditSandbox ? [] : args);
BankConnectionSettings bankSettings;
PluggyOptions pluggy;
string? bankDiagnostic = null;
try
{
    bankSettings = BankConnectionSettings.Read(builder.Configuration);
    pluggy = PluggyOptions.Read(builder.Configuration, bankSettings);
}
catch (BankConfigurationException error)
{
    bankDiagnostic = error.Message;
    bankSettings = new(BankConnectionProfile.Disabled, ConfigurationUnavailable: true);
    pluggy = new() { Profile = bankSettings.Profile };
}
builder.Services.AddSingleton(bankSettings);
builder.Services.AddSingleton(pluggy);
if (bankSettings.UsesPluggy)
{
    builder.Services.AddHttpClient<PluggyClient>(client =>
    {
        client.BaseAddress = new Uri("https://api.pluggy.ai");
        client.Timeout = TimeSpan.FromSeconds(30);
    }).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
    builder.Services.AddHostedService<PluggySyncWorker>();
    builder.Services.AddScoped<PluggyConnectionService>();
    builder.Services.AddScoped<PluggyReferenceReconciliation>();
}
ForwardedHeadersOptions? trustedForwarding = TrustedForwarding.ReadOptions(builder.Configuration);
builder.Services.AddHttpsRedirection(options => options.HttpsPort = 443);

builder.Services.AddScoped<BrowserSessions>();
builder.Services.AddSingleton(TimeProvider.System);
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("Eora");
if (builder.Configuration["Security:DataProtectionKeyPath"] is { Length: > 0 } keyPath)
{
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
}
CookieSecurePolicy secureCookies = builder.Environment.IsDevelopment()
    ? CookieSecurePolicy.SameAsRequest
    : CookieSecurePolicy.Always;
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "eora.session";
    options.Cookie.Path = "/api";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = secureCookies;
    options.SlidingExpiration = false;
    options.Events.OnValidatePrincipal = async context =>
    {
        BrowserSessions sessions = context.HttpContext.RequestServices.GetRequiredService<BrowserSessions>();
        if (!await sessions.IsActiveAsync(context.Principal, context.HttpContext.RequestAborted))
        {
            context.RejectPrincipal();
        }
    };
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});
builder.Services.AddAuthorization(options =>
{
    AuthorizationPolicy personalAccess = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireClaim(ClaimTypes.NameIdentifier)
        .RequireClaim(WorkspaceScope.Claim)
        .Build();
    options.DefaultPolicy = personalAccess;
    options.FallbackPolicy = personalAccess;
});

ApiRequestLimits requestLimits = ApiRequestLimits.ReadOptions(builder.Configuration);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = requestLimits.MaxBodyBytes);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = ApiRequestLimits.RejectRateLimitAsync;
    options.AddPolicy(ApiRequestLimits.Policy, requestLimits.Partition);
});

string connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "A string de conexão 'DefaultConnection' não foi configurada."
    );

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = ValidateCsrfFilter.HeaderName;
    options.SuppressReadingTokenFromFormBody = true;
    options.Cookie.Name = "eora.csrf";
    options.Cookie.Path = "/api";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = secureCookies;
});

builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context => ApiProblems.Complete(context.HttpContext, context.ProblemDetails));

// MVC
builder.Services.AddControllers(options =>
    {
        options.Filters.Add<ValidateCsrfFilter>();
        ApiProblems.ConfigureBindingMessages(options.ModelBindingMessageProvider);
    })
    .AddJsonOptions(options => options.AllowInputFormatterExceptionMessages = false)
    .ConfigureApiBehaviorOptions(options =>
    {
        foreach (var (status, error) in options.ClientErrorMapping)
        {
            error.Title = ApiProblems.Title(status);
        }

        var defaultResponse = options.InvalidModelStateResponseFactory;
        options.InvalidModelStateResponseFactory = context =>
        {
            ApiProblems.LocalizeBindingErrors(context.ModelState);
            return defaultResponse(context);
        };
    });

// Validação automática dos DTOs
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddFluentValidationAutoValidation();

// Documentação da API
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Eora API",
        Version = "v1",
        Description = "Para entrar, obtenha um token em GET /api/session/csrf e use-o em POST /api/session/login. "
            + "O navegador guarda o cookie eora.session. Consulte o token CSRF novamente após o login "
            + "e envie X-CSRF-Token nas gravações."
    });
    options.OperationFilter<BrowserCsrfOperationFilter>();
    string xmlFile =
        $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";

    string xmlPath = Path.Combine(
        AppContext.BaseDirectory,
        xmlFile
    );

    options.IncludeXmlComments(xmlPath);
});

// Persistência
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped(services =>
{
    var accessor = services.GetRequiredService<IHttpContextAccessor>();
    return new WorkspaceScope(() =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(WorkspaceScope.Claim), out Guid id) ? id : null);
});
builder.Services.AddDbContext<AppDbContext>(options => options
    .UseNpgsql(connectionString)
    .EnableSensitiveDataLogging(false));
builder.Services.AddScoped<IIngestionReferenceStore, EfIngestionReferenceStore>();

builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.None);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.None);
builder.Logging.AddFilter("Microsoft.Extensions.Diagnostics.HealthChecks", LogLevel.None);
builder.Logging.AddFilter("Npgsql", LogLevel.None);

// Serviços da aplicação
builder.Services.AddScoped<ITransactionService, TransactionService>();
builder.Services.AddScoped<ILedgerReadService, LedgerReadService>();
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<IIngestionNormalizer, IngestionNormalizer>();
builder.Services.AddScoped<EfImportStore>();
builder.Services.AddScoped<IImportStore>(services => services.GetRequiredService<EfImportStore>());
builder.Services.AddScoped<IImportService, ImportService>();
builder.Services.AddScoped<IImportedEntryService, ImportedEntryService>();
builder.Services.AddScoped<IBankBatchRefresh, PluggyBatchRefresh>();
builder.Services.AddScoped<BillPaymentReconciler>();
builder.Services.AddScoped<DemoBankSync>();
builder.Services.AddSingleton<SpreadsheetReader>();
builder.Services.AddScoped<ISpreadsheetImportService, SpreadsheetImportService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<ICategoryLimitService, CategoryLimitService>();
builder.Services.AddScoped<SavingsGoalService>();
builder.Services.AddScoped<SavingsContributionService>();

// A lista do ambiente substitui todos os índices da configuração compartilhada.
var originsSection = builder.Configuration.GetSection($"Security:{builder.Environment.EnvironmentName}:AllowedOrigins");
string[] allowedOrigins = (originsSection.Exists() ? originsSection : builder.Configuration.GetSection("Security:AllowedOrigins"))
    .Get<string[]>() ?? [];
foreach (string origin in allowedOrigins)
{
    if (!Uri.TryCreate(origin, UriKind.Absolute, out Uri? uri)
        || (uri.Scheme != "https" && !(builder.Environment.IsDevelopment() && uri.Scheme == "http"))
        || uri.UserInfo.Length != 0
        || !string.Equals(origin, uri.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException("Security:AllowedOrigins deve conter origens HTTPS completas sem barra final. HTTP é permitido em desenvolvimento.");
    }
}

builder.Services.AddCors(options => options.AddPolicy("Frontend", policy => policy
    .WithOrigins(allowedOrigins)
    .WithMethods(HttpMethods.Get, HttpMethods.Post, HttpMethods.Put, HttpMethods.Delete)
    .WithHeaders("Content-Type", "Idempotency-Key", "X-Transaction-Version",
        Eora.Api.Controllers.CategoryLimitController.VersionHeader,
        Eora.Api.Controllers.SavingsGoalController.VersionHeader, "X-CSRF-Token")
    .AllowCredentials()
    .WithExposedHeaders("Retry-After")));

// Monitoramento
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>();

WebApplication app = builder.Build();
if (bankDiagnostic is not null)
    app.Logger.LogWarning("Integração bancária indisponível. {Diagnostico}", bankDiagnostic);
if (migrateDatabase)
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    Console.WriteLine("Migrations aplicadas.");
    return;
}
if (auditSandbox)
{
    if (bankSettings.Profile != BankConnectionProfile.PluggySandbox)
    {
        Console.Error.WriteLine("O diagnóstico requer PluggySandbox.");
        Environment.ExitCode = 1;
        return;
    }
    await using var scope = app.Services.CreateAsyncScope();
    await PluggyCardAudit.RunAsync(scope.ServiceProvider);
    return;
}
if (assignPersonal)
{
    await using var scope = app.Services.CreateAsyncScope();
    Environment.ExitCode = await PluggyPersonalAccess.AssignAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), bankSettings, args[1]);
    return;
}
if (linkPluggy)
{
    await using var scope = app.Services.CreateAsyncScope();
    Environment.ExitCode = await PluggyConnectionProvisioning.RunAsync(scope.ServiceProvider, args[1], args[2]);
    return;
}
if (provisionUser)
{
    await using var scope = app.Services.CreateAsyncScope();
    Environment.ExitCode = await UserProvisioningCommand.RunAsync(
        scope.ServiceProvider.GetRequiredService<AppDbContext>(), args[1]);
    return;
}

if (trustedForwarding is not null)
{
    app.UseForwardedHeaders(trustedForwarding);
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

if (app.Environment.IsDevelopment())
{
    using IServiceScope scope = app.Services.CreateScope();

    AppDbContext database = scope.ServiceProvider
        .GetRequiredService<AppDbContext>();

    await database.Database.MigrateAsync();
    await DevelopmentDatabaseSeeder.SeedAsync(database);
}

// Tratamento global de exceções
app.UseMiddleware<ExceptionMiddleware>();

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseRouting();
app.UseCors("Frontend");

app.Use((context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Headers.CacheControl = "no-store";
    }

    return next(context);
});
app.UseStatusCodePages(context =>
{
    HttpContext http = context.HttpContext;
    return http.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
        ? ApiProblems.WriteAsync(http, http.Response.StatusCode)
        : Task.CompletedTask;
});
app.UseRateLimiter();
app.Use((context, next) => context.Request.ContentLength > requestLimits.MaxBodyBytes
    ? ApiRequestLimits.RejectOversizedBodyAsync(context)
    : next(context));
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers().RequireRateLimiting(ApiRequestLimits.Policy);

app.MapHealthChecks("/health").AllowAnonymous();
if (bankSettings.UsesPluggy) app.MapPluggy();

await app.RunAsync();

/// <summary>Entrada da API usada pelo host de testes HTTP.</summary>
public partial class Program;
