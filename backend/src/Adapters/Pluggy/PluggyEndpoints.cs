using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Middlewares;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal static class PluggyEndpoints
{
    private const string SignatureHeader = "X-Pluggy-Signature";
    private static readonly TimeSpan SignatureWindow = TimeSpan.FromMinutes(5);

    internal static void MapPluggy(this WebApplication app)
    {
        app.MapPost("/api/pluggy/webhook", ReceiveAsync).AllowAnonymous()
            .RequireRateLimiting(ApiRequestLimits.Policy)
            .WithSummary("Recebe um evento do Pluggy Sandbox.")
            .WithDescription("Requer assinatura X-Pluggy-Signature válida. A entrega solicita uma nova leitura no servidor.")
            .Produces(StatusCodes.Status202Accepted).Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized).Produces(StatusCodes.Status413PayloadTooLarge)
            .Produces(StatusCodes.Status429TooManyRequests);
        app.MapGet("/api/pluggy/status", async (AppDbContext database, CancellationToken cancellationToken) =>
            await database.PluggyConnections.Where(item => item.WorkspaceId == database.WorkspaceId)
                .OrderBy(item => item.SourceId)
                .Select(item => new PluggySyncOverview(item.SourceId, item.Status.ToString(), item.LastSuccessAt, item.NextAttemptAt))
                .ToListAsync(cancellationToken))
            .RequireRateLimiting(ApiRequestLimits.Policy)
            .WithSummary("Consulta o estado da sincronização das conexões Sandbox do espaço atual.");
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
        if (notification.Event is "item/updated" or "item/created" or "item/error" or
            "transactions/created" or "transactions/updated")
        {
            await database.Database.ExecuteSqlInterpolatedAsync($"""
                WITH received AS (
                    INSERT INTO "PluggyEventReceipts" ("ItemId", "EventId", "ReceivedAt")
                    SELECT "ItemId", {notification.EventId}, {now}
                    FROM "PluggyConnections"
                    WHERE "ItemId" = {notification.ItemId}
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

    private sealed record PluggyNotification(string? Event, string? ClientId, Guid ItemId, Guid EventId);
}

internal sealed record PluggySyncOverview(Guid SourceId, string Status, DateTimeOffset? LastSuccessAt, DateTimeOffset NextAttemptAt);
