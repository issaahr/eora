using HouseholdExpenseManager.Api.Configuration;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Middlewares;
using HouseholdExpenseManager.Api.Exceptions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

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
            .WithDescription("Requer assinatura X-Pluggy-Signature vÃƒÂ¡lida. A entrega solicita uma nova leitura no servidor.")
            .Produces(StatusCodes.Status202Accepted).Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized).Produces(StatusCodes.Status413PayloadTooLarge)
            .Produces(StatusCodes.Status429TooManyRequests);
        app.MapGet("/api/pluggy/status", async (AppDbContext database, HttpContext http, CancellationToken token) =>
        {
            var connections = await database.PluggyConnections.AsNoTracking()
                .Where(item => item.WorkspaceId == database.WorkspaceId)
                .OrderBy(item => item.SourceId).ToListAsync(token);
            bool canConnect = settings.UsesWidget || settings.CanLinkPersonal(http.User.Identity?.Name);
            return connections.Select(item => PluggySyncOverview.From(item, settings.Profile, canConnect)).ToArray();
        })
            .RequireRateLimiting(ApiRequestLimits.Policy)
            .WithSummary("Consulta o estado de cada conexÃƒÂ£o bancÃƒÂ¡ria do espaÃƒÂ§o atual.");

        if (settings.Profile == BankConnectionProfile.MeuPluggy)
        {
            app.MapPost("/api/pluggy/personal", async (PersonalBankLink input, HttpContext http,
                PluggyConnectionService service, CancellationToken token) =>
            {
                if (!settings.CanLinkPersonal(http.User.Identity?.Name)) return Results.Forbid();
                if (input.ItemId == Guid.Empty) throw new BusinessException("Informe um item vÃ¡lido.");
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
                return Results.Problem(ApiProblems.Create(http, StatusCodes.Status400BadRequest, detail: "Informe uma conexÃƒÂ£o vÃƒÂ¡lida."));
            }
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(await service.StartAsync(input.SourceId, cancellationToken));
        }).WithSummary("Emite um token temporÃƒÂ¡rio para adicionar ou reconectar um banco.")
            .WithDescription("Exige sessÃƒÂ£o e X-CSRF-Token. Use sourceId apenas para renovar uma conexÃƒÂ£o do espaÃƒÂ§o.")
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
                return Results.Problem(ApiProblems.Create(http, StatusCodes.Status400BadRequest, detail: "Informe uma tentativa e um item vÃƒÂ¡lidos."));
            }
            return Results.Ok(await service.CompleteAsync(attemptId, input.ItemId, cancellationToken, input.InstitutionCode, input.Mappings));
        }).WithSummary("Valida e vincula o item confirmado pela Pluggy.")
            .WithDescription("Exige sessÃƒÂ£o e X-CSRF-Token. No retorno OAuth, o item pode ser recuperado pelo evento assinado.")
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
        if (PluggyWireValues.TriggersSync(notification.Event))
        {
            await database.Database.ExecuteSqlInterpolatedAsync($"""
                WITH received AS (
                    INSERT INTO "PluggyEventReceipts" ("ItemId", "EventId", "ReceivedAt")
                    SELECT "ItemId", {notification.EventId}, {now}
                    FROM "PluggyConnections"
                    WHERE coalesce("CurrentItemId", "ItemId") = {notification.ItemId} AND "Profile" = {options.Profile.ToString()}
                    ON CONFLICT ("ItemId", "EventId") DO NOTHING
                    RETURNING "ItemId"
                )
                UPDATE "PluggyConnections" AS connection
                SET "LastSignalAt" = greatest(connection."LastSignalAt", {now}),
                    "NextAttemptAt" = least(connection."NextAttemptAt", {now})
                FROM received
                WHERE connection."ItemId" = received."ItemId"
                """, cancellationToken);
        }
        if (PluggyWireValues.ReportsConnectedItem(notification.Event) && Guid.TryParse(notification.ClientUserId, out Guid attemptId))
        {
            await database.PluggyConnectAttempts.Where(attempt => attempt.Profile == options.Profile && attempt.Id == attemptId && attempt.ExpiresAt > now &&
                attempt.TargetItemId == null && attempt.ObservedItemId == null && attempt.CompletedItemId == null)
                .ExecuteUpdateAsync(update => update.SetProperty(attempt => attempt.ObservedItemId, notification.ItemId),
                    cancellationToken);
        }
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

    private sealed record PluggyNotification(string? Event, string? ClientId, Guid ItemId, Guid EventId, string? ClientUserId);
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<BankConnectionStatus>))]
internal enum BankConnectionStatus
{
    Pending, Ready, Failed, ReauthorizationRequired, AwaitingReconciliation, IdentificationRequired, InactiveProfile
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
