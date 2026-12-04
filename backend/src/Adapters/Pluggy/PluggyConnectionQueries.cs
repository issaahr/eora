using Eora.Api.Configuration;
using Eora.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Eora.Api.Adapters.Pluggy;

internal static class PluggyConnectionQueries
{
    internal static async Task<PluggySyncOverview[]> ReadStatusAsync(AppDbContext database, BankConnectionProfile profile,
        bool canConnect, CancellationToken token)
    {
        var connections = await database.PluggyConnections.AsNoTracking()
            .Where(connection => connection.WorkspaceId == database.WorkspaceId)
            .OrderBy(connection => connection.SourceId).ToListAsync(token);
        return connections.Select(connection => PluggySyncOverview.From(connection, profile, canConnect)).ToArray();
    }

    internal static async Task RecordSignalAsync(AppDbContext database, BankConnectionProfile profile,
        PluggyNotification notification, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (PluggyWireValues.TriggersSync(notification.Event))
        {
            await database.Database.ExecuteSqlInterpolatedAsync($"""
                WITH received AS (
                    INSERT INTO "PluggyEventReceipts" ("ItemId", "EventId", "ReceivedAt")
                    SELECT "ItemId", {notification.EventId}, {now}
                    FROM "PluggyConnections"
                    WHERE coalesce("CurrentItemId", "ItemId") = {notification.ItemId} AND "Profile" = {profile.ToString()}
                      AND "Status" <> {PluggySyncStatus.Disconnected.ToString()}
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
            await database.PluggyConnectAttempts.Where(attempt => attempt.Profile == profile && attempt.Id == attemptId && attempt.ExpiresAt > now &&
                attempt.TargetItemId == null && attempt.ObservedItemId == null && attempt.CompletedItemId == null)
                .ExecuteUpdateAsync(update => update.SetProperty(attempt => attempt.ObservedItemId, notification.ItemId),
                    cancellationToken);
        }
    }
}
