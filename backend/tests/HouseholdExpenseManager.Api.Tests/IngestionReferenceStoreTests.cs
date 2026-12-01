using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Data.Ingestion;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Security;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace HouseholdExpenseManager.Api.Tests;

public sealed class IngestionReferenceStoreTests
{
    private const string TestConnectionVariable = "EORA_TEST_INGESTION_POSTGRES";
    private const string FirstExternalAccount = "conta-A";
    private const string SecondExternalAccount = "conta-B";
    private const string MovementReference = "movimento-1";

    [Fact]
    public async Task SourcesResolveWithinTheirWorkspaceAndKeepExternalReferencesSeparate()
    {
        DbContextOptions<AppDbContext> options = CreateOptions();
        EoraUser firstUser = CreateUser();
        EoraUser secondUser = CreateUser();
        await using AppDbContext first = CreateContext(options, firstUser.Workspace.Id);
        await using AppDbContext second = CreateContext(options, secondUser.Workspace.Id);
        Account firstAccount = new() { WorkspaceId = first.WorkspaceId, Name = "Conta interna A" };
        Account secondAccount = new() { WorkspaceId = second.WorkspaceId, Name = "Conta interna B" };
        Account anotherFirstAccount = new() { WorkspaceId = first.WorkspaceId, Name = "Reserva interna A" };
        first.Users.AddRange(firstUser, secondUser);
        first.Accounts.AddRange(firstAccount, secondAccount, anotherFirstAccount);
        await first.SaveChangesAsync();

        IIngestionReferenceStore firstStore = new EfIngestionReferenceStore(first);
        IIngestionReferenceStore secondStore = new EfIngestionReferenceStore(second);
        Guid firstSource = await firstStore.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
        Guid alternateSource = await firstStore.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
        Guid secondSource = await secondStore.CreateSourceAsync(IngestionSourceKind.SpreadsheetBatch, default);

        Assert.Null(await firstStore.ResolveAccountAsync(firstSource, FirstExternalAccount, default));
        await firstStore.BindAccountAsync(firstSource, FirstExternalAccount, firstAccount.Id, default);
        await firstStore.BindAccountAsync(firstSource, FirstExternalAccount, firstAccount.Id, default);
        await firstStore.BindAccountAsync(alternateSource, SecondExternalAccount, firstAccount.Id, default);
        await secondStore.BindAccountAsync(secondSource, FirstExternalAccount, secondAccount.Id, default);

        Assert.Equal(firstAccount.Id, await firstStore.ResolveAccountAsync(firstSource, FirstExternalAccount, default));
        Assert.Equal(firstAccount.Id, await firstStore.ResolveAccountAsync(alternateSource, SecondExternalAccount, default));
        Assert.Equal(secondAccount.Id, await secondStore.ResolveAccountAsync(secondSource, FirstExternalAccount, default));
        Assert.Null(await firstStore.ResolveAccountAsync(firstSource, "conta-a", default));
        Assert.Null(await secondStore.ResolveAccountAsync(firstSource, FirstExternalAccount, default));
        Assert.Null(await firstStore.ResolveAccountAsync(secondSource, FirstExternalAccount, default));

        await Assert.ThrowsAsync<ConflictException>(() =>
            firstStore.BindAccountAsync(firstSource, FirstExternalAccount, anotherFirstAccount.Id, default));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            firstStore.BindAccountAsync(secondSource, "outra-referencia", firstAccount.Id, default));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            firstStore.BindAccountAsync(firstSource, "outra-referencia", secondAccount.Id, default));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            secondStore.RegisterMovementReferenceAsync(firstSource, FirstExternalAccount, MovementReference, default));

        Assert.True(await firstStore.RegisterMovementReferenceAsync(firstSource, FirstExternalAccount, MovementReference, default));
        Assert.False(await firstStore.RegisterMovementReferenceAsync(firstSource, FirstExternalAccount, MovementReference, default));
        Assert.True(await firstStore.RegisterMovementReferenceAsync(alternateSource, SecondExternalAccount, MovementReference, default));
        Assert.True(await secondStore.RegisterMovementReferenceAsync(secondSource, FirstExternalAccount, MovementReference, default));
        Assert.Empty(await first.PersonalTransactions.ToListAsync());
        Assert.Empty(await second.PersonalTransactions.ToListAsync());

        if (first.Database.IsNpgsql())
        {
            await AssertDatabaseIsolationAsync(first, firstSource, secondSource, firstAccount.Id, secondAccount.Id);
            await AssertConcurrentRegistrationAsync(options, first.WorkspaceId, alternateSource, firstAccount.Id, anotherFirstAccount.Id);
        }
    }

    private static async Task AssertDatabaseIsolationAsync(
        AppDbContext context, Guid firstSource, Guid secondSource, int firstAccountId, int secondAccountId)
    {
        string crossSpaceRef = "referencia-de-outro-espaco";
        PostgresException foreignSource = await Assert.ThrowsAsync<PostgresException>(() =>
            context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "IngestionAccountLinks" ("WorkspaceId", "SourceId", "ExternalAccountRef", "AccountId")
                VALUES ({context.WorkspaceId}, {secondSource}, {crossSpaceRef}, {firstAccountId})
                """));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, foreignSource.SqlState);
        Assert.StartsWith("FK_IngestionAccountLinks_IngestionSources_", foreignSource.ConstraintName);

        PostgresException foreignAccount = await Assert.ThrowsAsync<PostgresException>(() =>
            context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "IngestionAccountLinks" ("WorkspaceId", "SourceId", "ExternalAccountRef", "AccountId")
                VALUES ({context.WorkspaceId}, {firstSource}, {crossSpaceRef}, {secondAccountId})
                """));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, foreignAccount.SqlState);
        Assert.StartsWith("FK_IngestionAccountLinks_Accounts_", foreignAccount.ConstraintName);

        PostgresException foreignMovement = await Assert.ThrowsAsync<PostgresException>(() =>
            context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "IngestionMovementReferences" ("WorkspaceId", "SourceId", "ExternalAccountRef", "ExternalMovementRef")
                VALUES ({context.WorkspaceId}, {secondSource}, {FirstExternalAccount}, {MovementReference})
                """));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, foreignMovement.SqlState);
        Assert.StartsWith("FK_IngestionMovementReferences_IngestionAccountLinks_", foreignMovement.ConstraintName);
    }

    private static async Task AssertConcurrentRegistrationAsync(
        DbContextOptions<AppDbContext> options, Guid workspaceId, Guid sourceId, int accountId, int anotherAccountId)
    {
        await using AppDbContext left = CreateContext(options, workspaceId);
        await using AppDbContext right = CreateContext(options, workspaceId);
        IIngestionReferenceStore leftStore = new EfIngestionReferenceStore(left);
        IIngestionReferenceStore rightStore = new EfIngestionReferenceStore(right);
        const string concurrentAccountRef = "conta-recebida-em-paralelo";

        bool[] bindings = await Task.WhenAll(
            TryBindAsync(leftStore, sourceId, concurrentAccountRef, accountId),
            TryBindAsync(rightStore, sourceId, concurrentAccountRef, anotherAccountId));
        Assert.Single(bindings, succeeded => succeeded);
        Assert.Equal(bindings[0] ? accountId : anotherAccountId,
            await leftStore.ResolveAccountAsync(sourceId, concurrentAccountRef, default));

        bool[] movements = await Task.WhenAll(
            leftStore.RegisterMovementReferenceAsync(sourceId, concurrentAccountRef, MovementReference, default),
            rightStore.RegisterMovementReferenceAsync(sourceId, concurrentAccountRef, MovementReference, default));
        Assert.Single(movements, created => created);
    }

    private static async Task<bool> TryBindAsync(IIngestionReferenceStore store, Guid sourceId, string reference, int accountId)
    {
        try
        {
            await store.BindAccountAsync(sourceId, reference, accountId, default);
            return true;
        }
        catch (ConflictException)
        {
            return false;
        }
    }

    private static DbContextOptions<AppDbContext> CreateOptions()
    {
        var builder = new DbContextOptionsBuilder<AppDbContext>();
        string? connection = Environment.GetEnvironmentVariable(TestConnectionVariable);
        return string.IsNullOrWhiteSpace(connection)
            ? builder.UseInMemoryDatabase(Guid.NewGuid().ToString()).Options
            : builder.UseNpgsql(connection).Options;
    }

    private static AppDbContext CreateContext(DbContextOptions<AppDbContext> options, Guid workspaceId) =>
        new(options, new WorkspaceScope(() => workspaceId));

    private static EoraUser CreateUser()
    {
        string username = $"ingestao-teste-{Guid.NewGuid():N}";
        return new EoraUser
        {
            Username = username, NormalizedUsername = username.ToUpperInvariant(), PasswordHash = Guid.NewGuid().ToString("N")
        };
    }
}
