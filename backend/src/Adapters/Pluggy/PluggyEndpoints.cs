using Eora.Api.Configuration;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Eora.Api.Data;
using Eora.Api.Middlewares;
using Eora.Api.Exceptions;
using Microsoft.AspNetCore.Antiforgery;


namespace Eora.Api.Adapters.Pluggy;

internal static class PluggyEndpoints
{
    private const string SignatureHeader = "X-Pluggy-Signature";
    private static readonly TimeSpan SignatureWindow = TimeSpan.FromMinutes(5);

    internal static void MapPluggy(this WebApplication app)
    {
        var settings = app.Services.GetRequiredService<BankConnectionSettings>();
        if (!string.IsNullOrWhiteSpace(app.Services.GetRequiredService<PluggyOptions>().WebhookSecret))
            app.MapPost("/api/pluggy/webhook", ReceiveAsync).AllowAnonymous()
            .RequireRateLimiting(ApiRequestLimits.Policy)
            .WithSummary("Recebe um evento assinado do Pluggy.")
            .WithDescription("Requer assinatura X-Pluggy-Signature válida. A entrega solicita uma nova leitura no servidor.")
            .Produces(StatusCodes.Status202Accepted).Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized).Produces(StatusCodes.Status413PayloadTooLarge)
            .Produces(StatusCodes.Status429TooManyRequests);
        app.MapGet("/api/pluggy/status", async (AppDbContext database, CancellationToken token) =>
        {
            bool canConnect = settings.UsesWidget || await PluggyPersonalAccess.AllowsAsync(database, settings, database.WorkspaceId, token);
            return await PluggyConnectionQueries.ReadStatusAsync(database, settings.Profile, canConnect, token);
        })
            .RequireRateLimiting(ApiRequestLimits.Policy)
            .WithSummary("Consulta o estado de cada conexão bancária do espaço atual.");

        app.MapPost("/api/pluggy/connections/{sourceId:guid}/disconnect", async (Guid sourceId, AppDbContext database,
            PluggyConnectionService service, CancellationToken token) =>
        {
            if (!settings.UsesWidget && !await PluggyPersonalAccess.AllowsAsync(database, settings, database.WorkspaceId, token))
                return Results.Forbid();
            await service.DisconnectAsync(sourceId, token);
            return Results.NoContent();
        }).RequireAuthorization().RequireRateLimiting(ApiRequestLimits.Policy).AddEndpointFilter(ProtectConnectAsync)
          .WithSummary("Interrompe as leituras locais e preserva o histórico da origem.")
          .Produces(204).ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(429);

        if (settings.Profile == BankConnectionProfile.MeuPluggy)
        {
            app.MapPost("/api/pluggy/personal", async (PersonalBankLink input, AppDbContext database,
                PluggyConnectionService service, CancellationToken token) =>
            {
                if (!await PluggyPersonalAccess.AllowsAsync(database, settings, database.WorkspaceId, token)) return Results.Forbid();
                if (input.ItemId == Guid.Empty) throw new BusinessException("Informe um item válido.");
                return Results.Ok(await service.LinkPersonalAsync(input, token));
            }).RequireAuthorization().RequireRateLimiting(ApiRequestLimits.Policy).AddEndpointFilter(ProtectConnectAsync)
              .WithSummary("Vincula ou renova um item autorizado pelo titular no Meu Pluggy.")
              .Produces<PluggyLinkResult>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403)
              .ProducesProblem(404).ProducesProblem(409).ProducesProblem(413).ProducesProblem(415)
              .ProducesProblem(429).ProducesProblem(502);
        }
        if (!settings.UsesWidget) return;
        var connect = app.MapGroup("/api/pluggy/connect/attempts").RequireAuthorization()
            .RequireRateLimiting(ApiRequestLimits.Policy).AddEndpointFilter(ProtectConnectAsync);
        connect.MapPost("", async (StartPluggyConnection input, PluggyConnectionService service, HttpContext http,
            CancellationToken cancellationToken) =>
        {
            if (input.SourceId == Guid.Empty)
            {
                throw new BusinessException("Informe uma conexão válida.");
            }
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(await service.StartAsync(input.SourceId, cancellationToken));
        }).WithSummary("Emite um token temporário para adicionar ou reconectar um banco.")
            .WithDescription("Exige sessão e X-CSRF-Token. Use sourceId apenas para renovar uma conexão do espaço. No perfil regular, connectorIds vazio indica seleção pelo catálogo do widget.")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces<PluggyConnectSession>().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge).ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status429TooManyRequests).ProducesProblem(StatusCodes.Status502BadGateway);

        connect.MapPost("/{attemptId:guid}/complete", async (Guid attemptId, CompletePluggyConnection input,
            PluggyConnectionService service, CancellationToken cancellationToken) =>
        {
            if (attemptId == Guid.Empty || input.ItemId == Guid.Empty)
            {
                throw new BusinessException("Informe uma tentativa e um item válidos.");
            }
            return Results.Ok(await service.CompleteAsync(attemptId, input.ItemId, cancellationToken, input.InstitutionCode, input.Mappings));
        }).WithSummary("Valida e vincula o item confirmado pela Pluggy.")
            .WithDescription("Exige sessão e X-CSRF-Token. No retorno OAuth, o item pode ser recuperado pelo evento assinado.")
            .Produces<PluggyLinkResult>().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge).ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status502BadGateway);
    }

    private static async ValueTask<object?> ProtectConnectAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        await http.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(http);
        return await next(context);
    }

    private static async Task<IResult> ReceiveAsync(HttpRequest request, AppDbContext database, PluggyOptions options,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        DateTimeOffset now = clock.GetUtcNow();
        if (!TryReadSignature(request.Headers[SignatureHeader], now, out long timestamp, out byte[] signature))
        {
            return Results.Unauthorized();
        }
        using var stream = new MemoryStream();
        await request.Body.CopyToAsync(stream, cancellationToken);
        byte[] body = stream.ToArray();
        byte[] prefix = Encoding.UTF8.GetBytes(FormattableString.Invariant($"{timestamp}."));
        byte[] signedMessage = [.. prefix, .. body];
        byte[] expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(options.WebhookSecret), signedMessage);
        if (!CryptographicOperations.FixedTimeEquals(signature, expected))
        {
            return Results.Unauthorized();
        }

        PluggyNotification? notification;
        try
        {
            notification = JsonSerializer.Deserialize<PluggyNotification>(body, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return Results.BadRequest();
        }
        if (notification is null || notification.ItemId == Guid.Empty || notification.EventId == Guid.Empty ||
            !string.Equals(notification.ClientId, options.ClientId, StringComparison.Ordinal))
        {
            return Results.BadRequest();
        }
        await PluggyConnectionQueries.RecordSignalAsync(database, options.Profile, notification, now, cancellationToken);
        return Results.Accepted();
    }

    private static bool TryReadSignature(string? header, DateTimeOffset now, out long timestamp, out byte[] signature)
    {
        timestamp = 0;
        signature = [];
        if (header?.Split(',') is not [string rawTime, string rawSignature] ||
            !rawTime.StartsWith("t=", StringComparison.Ordinal) ||
            !long.TryParse(rawTime.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out timestamp) ||
            timestamp < now.Subtract(SignatureWindow).ToUnixTimeSeconds() ||
            timestamp > now.Add(SignatureWindow).ToUnixTimeSeconds() ||
            !rawSignature.StartsWith("v1=", StringComparison.Ordinal) || rawSignature.Length != 67)
        {
            return false;
        }
        try
        {
            signature = Convert.FromHexString(rawSignature.AsSpan(3));
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

}

internal sealed record PluggyNotification(string? Event, string? ClientId, Guid ItemId, Guid EventId, string? ClientUserId);

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<BankConnectionStatus>))]
internal enum BankConnectionStatus
{
    Pending, Ready, Failed, ReauthorizationRequired, AwaitingReconciliation, IdentificationRequired, InactiveProfile, Disconnected
}

internal sealed record PluggySyncOverview(Guid SourceId, BankConnectionStatus Status, DateTimeOffset? LastSuccessAt,
    DateTimeOffset NextAttemptAt, string? BankName, bool Sandbox, bool? InstitutionDeclared, bool CanReconnect)
{
    internal static PluggySyncOverview From(PluggyConnection item, BankConnectionProfile profile, bool canConnect)
    {
        var status = item.Profile switch
        {
            null => BankConnectionStatus.IdentificationRequired,
            var saved when saved != profile => BankConnectionStatus.InactiveProfile,
            _ when item.Status == PluggySyncStatus.Disconnected => BankConnectionStatus.Disconnected,
            _ when item.InstitutionKey is null => BankConnectionStatus.IdentificationRequired,
            _ => item.Status switch
            {
                PluggySyncStatus.Pending => BankConnectionStatus.Pending,
                PluggySyncStatus.Ready => BankConnectionStatus.Ready,
                PluggySyncStatus.Failed => BankConnectionStatus.Failed,
                PluggySyncStatus.ReauthorizationRequired => BankConnectionStatus.ReauthorizationRequired,
                PluggySyncStatus.AwaitingReconciliation => BankConnectionStatus.AwaitingReconciliation,
                _ => throw new InvalidOperationException("Estado de sincronização desconhecido.")
            }
        };
        return new(item.SourceId, status, item.LastSuccessAt, item.NextAttemptAt, item.BankName,
            item.Profile == BankConnectionProfile.PluggySandbox, item.InstitutionKey is null ? null : item.InstitutionDeclared,
            canConnect && status != BankConnectionStatus.InactiveProfile);
    }
}
internal sealed record StartPluggyConnection(Guid? SourceId);
internal sealed record CompletePluggyConnection(Guid? ItemId, string? InstitutionCode = null, PluggyAccountAlias[]? Mappings = null);
