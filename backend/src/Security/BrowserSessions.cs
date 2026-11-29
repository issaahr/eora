using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Security;

/// <summary>Autentica usuários e controla sessões individuais persistentes.</summary>
public sealed class BrowserSessions(AppDbContext database, TimeProvider clock)
{
    public const string SessionIdClaim = "eora_session";
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);
    private static readonly PasswordHasher<string> Hasher = new();
    private static readonly string DummyPasswordHash = Hasher.HashPassword("", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));

    /// <summary>Verifica o hash de senha de uma conta ativa.</summary>
    public async Task<EoraUser?> AuthenticateAsync(string username, string password, CancellationToken cancellationToken)
    {
        string normalized = UserProvisioningCommand.NormalizeUsername(username);
        EoraUser? user = await database.Users.AsNoTracking().Include(entry => entry.Workspace)
            .SingleOrDefaultAsync(entry => entry.NormalizedUsername == normalized, cancellationToken);
        var result = Hasher.VerifyHashedPassword(normalized, user?.PasswordHash ?? DummyPasswordHash, password);
        return result != PasswordVerificationResult.Failed && user is { IsEnabled: true, Workspace: not null }
            ? user : null;
    }

    /// <summary>Substitui a sessão atual do navegador por uma nova sessão.</summary>
    public async Task<(string Token, DateTimeOffset ExpiresAt)> StartAsync(
        Guid userId, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        await RemoveAsync(principal, cancellationToken);
        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        DateTimeOffset expiresAt = clock.GetUtcNow().Add(Lifetime);
        database.BrowserSessions.Add(new BrowserSession
        {
            TokenHash = Hash(token), UserId = userId, ExpiresAt = expiresAt
        });
        await SaveSessionChangesAsync(cancellationToken);
        return (token, expiresAt);
    }

    /// <summary>Confere validade, identidade e espaço da sessão apresentada no cookie.</summary>
    public Task<bool> IsActiveAsync(ClaimsPrincipal? principal, CancellationToken cancellationToken)
    {
        string? token = principal?.FindFirstValue(SessionIdClaim);
        if (token is null
            || !Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out Guid userId)
            || !Guid.TryParse(principal?.FindFirstValue(WorkspaceScope.Claim), out Guid workspaceId))
        {
            return Task.FromResult(false);
        }

        string hash = Hash(token);
        DateTimeOffset now = clock.GetUtcNow();
        return database.BrowserSessions.AnyAsync(session =>
            session.TokenHash == hash && session.UserId == userId && session.ExpiresAt > now
            && session.User.IsEnabled && session.User.Workspace.Id == workspaceId, cancellationToken);
    }

    /// <summary>Revoga a sessão do navegador antes de remover seu cookie.</summary>
    public async Task EndAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        await RemoveAsync(principal, cancellationToken);
        await SaveSessionChangesAsync(cancellationToken);
    }

    private async Task RemoveAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        string? token = principal.FindFirstValue(SessionIdClaim);
        if (token is null) return;

        string hash = Hash(token);
        BrowserSession? session = await database.BrowserSessions.FindAsync([hash], cancellationToken);
        if (session is not null) database.BrowserSessions.Remove(session);
    }

    private async Task SaveSessionChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception) when (exception.Entries.All(entry =>
            entry.Entity is BrowserSession && entry.State == EntityState.Deleted))
        {
            foreach (var entry in exception.Entries) entry.State = EntityState.Detached;
            await database.SaveChangesAsync(cancellationToken);
        }
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
