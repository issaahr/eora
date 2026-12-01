using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Rules;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HouseholdExpenseManager.Api.Data.Ingestion;

/// <inheritdoc />
public sealed class EfIngestionReferenceStore(AppDbContext context) : IIngestionReferenceStore
{
    /// <inheritdoc />
    public async Task<Guid> CreateSourceAsync(IngestionSourceKind kind, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        IngestionSource source = new() { Id = Guid.NewGuid(), WorkspaceId = context.WorkspaceId, Kind = kind };
        context.IngestionSources.Add(source);
        await context.SaveChangesAsync(cancellationToken);
        return source.Id;
    }

    /// <inheritdoc />
    public Task<bool> SourceExistsAsync(Guid sourceId, CancellationToken cancellationToken)
    {
        Guid workspaceId = context.WorkspaceId;
        return context.IngestionSources.AnyAsync(
            source => source.WorkspaceId == workspaceId && source.Id == sourceId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task BindAccountAsync(
        Guid sourceId, string externalAccountRef, int accountId, CancellationToken cancellationToken)
    {
        ValidateReference(externalAccountRef, nameof(externalAccountRef));
        Guid workspaceId = context.WorkspaceId;
        if (!await context.PersonalAccounts.AnyAsync(account => account.Id == accountId, cancellationToken))
        {
            throw new NotFoundException("Conta não encontrada.");
        }

        int? existing = await FindAccountIdAsync(workspaceId, sourceId, externalAccountRef, cancellationToken);
        if (existing.HasValue)
        {
            EnsureSameAccount(existing.Value, accountId);
            return;
        }

        if (!await SourceExistsAsync(sourceId, cancellationToken))
        {
            throw new NotFoundException("Origem de ingestão não encontrada.");
        }

        IngestionAccountLink link = new()
        {
            WorkspaceId = workspaceId, SourceId = sourceId, ExternalAccountRef = externalAccountRef, AccountId = accountId
        };
        context.IngestionAccountLinks.Add(link);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsDuplicate(exception, IngestionReferenceConfiguration.AccountLinkKey))
        {
            context.Entry(link).State = EntityState.Detached;
            int? persisted = await FindAccountIdAsync(workspaceId, sourceId, externalAccountRef, cancellationToken);
            if (!persisted.HasValue)
            {
                throw;
            }
            EnsureSameAccount(persisted.Value, accountId);
        }
    }

    /// <inheritdoc />
    public Task<int?> ResolveAccountAsync(Guid sourceId, string externalAccountRef, CancellationToken cancellationToken)
    {
        ValidateReference(externalAccountRef, nameof(externalAccountRef));
        return FindAccountIdAsync(context.WorkspaceId, sourceId, externalAccountRef, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> RegisterMovementReferenceAsync(
        Guid sourceId, string externalAccountRef, string externalMovementRef, CancellationToken cancellationToken)
    {
        ValidateReference(externalAccountRef, nameof(externalAccountRef));
        ValidateReference(externalMovementRef, nameof(externalMovementRef));
        Guid workspaceId = context.WorkspaceId;
        if (await FindAccountIdAsync(workspaceId, sourceId, externalAccountRef, cancellationToken) is null)
        {
            throw new NotFoundException("Vínculo de conta não encontrado.");
        }

        if (await context.IngestionMovementReferences.AnyAsync(reference =>
            reference.WorkspaceId == workspaceId && reference.SourceId == sourceId &&
            reference.ExternalAccountRef == externalAccountRef && reference.ExternalMovementRef == externalMovementRef,
            cancellationToken))
        {
            return false;
        }

        IngestionMovementReference reference = new()
        {
            WorkspaceId = workspaceId, SourceId = sourceId,
            ExternalAccountRef = externalAccountRef, ExternalMovementRef = externalMovementRef
        };
        context.IngestionMovementReferences.Add(reference);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (IsDuplicate(exception, IngestionReferenceConfiguration.MovementReferenceKey))
        {
            context.Entry(reference).State = EntityState.Detached;
            return false;
        }
    }

    private Task<int?> FindAccountIdAsync(
        Guid workspaceId, Guid sourceId, string externalAccountRef, CancellationToken cancellationToken) =>
        context.IngestionAccountLinks
            .Where(link => link.WorkspaceId == workspaceId && link.SourceId == sourceId &&
                           link.ExternalAccountRef == externalAccountRef)
            .Select(link => (int?)link.AccountId)
            .SingleOrDefaultAsync(cancellationToken);

    private static bool IsDuplicate(DbUpdateException exception, string constraintName) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres &&
        postgres.ConstraintName == constraintName;

    private static void EnsureSameAccount(int existingAccountId, int accountId)
    {
        if (existingAccountId != accountId)
        {
            throw new ConflictException("A referência externa já está vinculada a outra conta.");
        }
    }

    private static void ValidateReference(string reference, string parameterName)
    {
        if (!IngestionReferenceRules.IsValid(reference))
        {
            throw new ArgumentException("Referência externa inválida.", parameterName);
        }
    }
}
