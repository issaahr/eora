using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Tests.Fixtures;

internal static class IngestionTestDatabase
{
    private const string TestConnectionVariable = "EORA_TEST_INGESTION_POSTGRES";

    public static DbContextOptions<AppDbContext> CreateOptions()
    {
        var builder = new DbContextOptionsBuilder<AppDbContext>();
        string? connection = Environment.GetEnvironmentVariable(TestConnectionVariable);
        return string.IsNullOrWhiteSpace(connection)
            ? builder.UseInMemoryDatabase(Guid.NewGuid().ToString()).Options
            : builder.UseNpgsql(connection).Options;
    }

    public static AppDbContext CreateContext(DbContextOptions<AppDbContext> options, Guid workspaceId) =>
        new(options, new WorkspaceScope(() => workspaceId));

    public static EoraUser CreateUser()
    {
        string username = $"ingestao-teste-{Guid.NewGuid():N}";
        return new EoraUser
        {
            Username = username, NormalizedUsername = username.ToUpperInvariant(), PasswordHash = Guid.NewGuid().ToString("N")
        };
    }
}
