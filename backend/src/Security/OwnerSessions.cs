using Microsoft.Extensions.Caching.Memory;

namespace HouseholdExpenseManager.Api.Security;

/// <summary>Mantém as sessões ativas da instância da API.</summary>
public sealed class OwnerSessions(IMemoryCache cache, TimeProvider clock)
{
    public const string SessionIdClaim = "eora-session";

    private static readonly TimeSpan lifetime = TimeSpan.FromHours(8);

    public (string Id, DateTimeOffset ExpiresAt) Create()
    {
        string id = Guid.NewGuid().ToString("N");
        DateTimeOffset expiresAt = clock.GetUtcNow().Add(lifetime);
        cache.Set((SessionIdClaim, id), expiresAt, lifetime);
        return (id, expiresAt);
    }

    public DateTimeOffset? GetExpiration(string? id) =>
        id is not null && cache.TryGetValue((SessionIdClaim, id), out DateTimeOffset expiresAt) && expiresAt > clock.GetUtcNow()
            ? expiresAt
            : null;

    public void End(string? id)
    {
        if (id is not null)
        {
            cache.Remove((SessionIdClaim, id));
        }
    }
}
