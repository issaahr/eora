using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Entities.Ingestion;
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
        Guid sourceId, string externalAccountRef, int accountId, IngestionAccountKind accountKind,
        CancellationToken cancellationToken)
    {
        ValidateReference(externalAccountRef, nameof(externalAccountRef));
        if (accountKind is not (IngestionAccountKind.BankAccount or IngestionAccountKind.CreditCard))
        {
            throw new ArgumentOutOfRangeException(nameof(accountKind));
        }

        Guid workspaceId = context.WorkspaceId;
        var account = await context.PersonalAccounts.SingleOrDefaultAsync(entry => entry.Id == accountId, cancellationToken);
        if (account is null)
        {
            throw new NotFoundException("Conta não encontrada.");
        }
        if (account.Kind != IngestionAccountKind.Unclassified && account.Kind != accountKind)
        {
            throw new ConflictException("A conta já tem outro tipo definido.");
        }

        var links = FindAccountLink(workspaceId, sourceId, externalAccountRef);
        var existing = await links.SingleOrDefaultAsync(cancellationToken);
        if (existing is not null)
        {
            await ConfirmExistingBindingAsync(existing, account, accountKind, cancellationToken);
            return;
        }

        if (!await SourceExistsAsync(sourceId, cancellationToken))
        {
            throw new NotFoundException("Origem de ingestão não encontrada.");
        }

        IngestionAccountLink link = new()
        {
            WorkspaceId = workspaceId, SourceId = sourceId, ExternalAccountRef = externalAccountRef,
            AccountId = accountId, Kind = accountKind
        };
        context.IngestionAccountLinks.Add(link);
        try
        {
            account.Kind = accountKind;
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("O tipo da conta foi definido em outra operação. Consulte a conta atual.");
        }
        catch (DbUpdateException exception) when (IsDuplicate(exception, IngestionReferenceConfiguration.AccountLinkKey))
        {
            context.Entry(link).State = EntityState.Detached;
            var persisted = await links.SingleOrDefaultAsync(cancellationToken);
            if (persisted is null)
            {
                throw;
            }
            await context.Entry(account).ReloadAsync(cancellationToken);
            await ConfirmExistingBindingAsync(persisted, account, accountKind, cancellationToken);
        }
    }

    /// <inheritdoc />
    public Task<IngestionAccountBinding?> ResolveAccountAsync(
        Guid sourceId, string externalAccountRef, CancellationToken cancellationToken)
    {
        ValidateReference(externalAccountRef, nameof(externalAccountRef));
        return FindAccountLink(context.WorkspaceId, sourceId, externalAccountRef)
            .Select(link => new IngestionAccountBinding(link.AccountId, link.Kind))
            .SingleOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> RegisterMovementReferenceAsync(
        Guid sourceId, string externalAccountRef, string externalMovementRef, CancellationToken cancellationToken)
    {
        ValidateReference(externalAccountRef, nameof(externalAccountRef));
        ValidateReference(externalMovementRef, nameof(externalMovementRef));
        Guid workspaceId = context.WorkspaceId;
        if (!await FindAccountLink(workspaceId, sourceId, externalAccountRef).AnyAsync(cancellationToken))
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

    private IQueryable<IngestionAccountLink> FindAccountLink(Guid workspaceId, Guid sourceId, string externalAccountRef) =>
        context.IngestionAccountLinks
            .Where(link => link.WorkspaceId == workspaceId && link.SourceId == sourceId &&
                           link.ExternalAccountRef == externalAccountRef);

    private static bool IsDuplicate(DbUpdateException exception, string constraintName) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres &&
        postgres.ConstraintName == constraintName;

    private async Task ConfirmExistingBindingAsync(
        IngestionAccountLink link, Entities.Account account, IngestionAccountKind accountKind, CancellationToken cancellationToken)
    {
        if (link.AccountId != account.Id)
        {
            throw new ConflictException("A referência externa já está vinculada a outra conta.");
        }
        if (link.Kind == accountKind && account.Kind == accountKind)
        {
            return;
        }
        if (link.Kind != IngestionAccountKind.Unclassified && link.Kind != accountKind ||
            account.Kind != IngestionAccountKind.Unclassified && account.Kind != accountKind)
        {
            throw new ConflictException("O vínculo já tem um tipo de conta definido.");
        }

        link.Kind = accountKind;
        account.Kind = accountKind;
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            var entry = context.Entry(link);
            await entry.ReloadAsync(cancellationToken);
            await context.Entry(account).ReloadAsync(cancellationToken);
            if (entry.State == EntityState.Detached || link.Kind != accountKind || account.Kind != accountKind)
            {
                throw new ConflictException("O tipo da conta foi definido em outra operação. Consulte o vínculo atual.");
            }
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
