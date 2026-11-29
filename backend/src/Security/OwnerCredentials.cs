using Microsoft.AspNetCore.Identity;

namespace HouseholdExpenseManager.Api.Security;

/// <summary>Valida a identidade do titular provisionado no servidor.</summary>
public sealed class OwnerCredentials
{
    public const string Subject = "eora-owner";

    private readonly PasswordHasher<string> hasher = new();
    private readonly string passwordHash;

    public OwnerCredentials(IConfiguration configuration)
    {
        Username = configuration["Owner:Username"]?.Trim() ?? "";
        passwordHash = configuration["Owner:PasswordHash"] ?? "";

        Span<byte> decoded = stackalloc byte[512];
        if (Username.Length is 0 or > 100
            || !Convert.TryFromBase64String(passwordHash, decoded, out int bytesWritten)
            || bytesWritten == 0)
        {
            throw new InvalidOperationException("Configure Owner:Username e Owner:PasswordHash no servidor.");
        }
    }

    public string Username { get; }

    public bool Matches(string username, string password)
    {
        PasswordVerificationResult result = hasher.VerifyHashedPassword(Subject, passwordHash, password);
        return result != PasswordVerificationResult.Failed
            && string.Equals(Username, username, StringComparison.Ordinal);
    }

    public static string HashPassword(string password) => new PasswordHasher<string>().HashPassword(Subject, password);
}
