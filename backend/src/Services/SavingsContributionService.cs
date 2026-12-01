using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Data.Configurations;
using HouseholdExpenseManager.Api.DTOs.SavingsGoal;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HouseholdExpenseManager.Api.Services;

public sealed class SavingsContributionService(AppDbContext context, TimeProvider clock)
{
    private const int TransferPageSize = 20;
    internal const int LastTransferPage = int.MaxValue / TransferPageSize;

    /// <summary>Lista os aportes da meta no espaço autenticado.</summary>
    /// <param name="goalId">Identificador interno da meta.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Aportes e suas transferências vinculadas.</returns>
    public async Task<IReadOnlyList<SavingsContributionResponse>> ListAsync(int goalId, CancellationToken cancellationToken)
    {
        await EnsureGoalAsync(goalId, cancellationToken);
        var contributions = await WithTransferDetails(ForGoal(goalId).AsNoTracking())
            .OrderByDescending(contribution => contribution.CreatedAt).ThenBy(contribution => contribution.Id)
            .ToListAsync(cancellationToken);
        return contributions.Select(Map).ToList();
    }

    /// <summary>Lista transferências próprias disponíveis para vincular a um aporte.</summary>
    /// <param name="page">Página, a partir de um.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Transferências ainda sem aporte vinculado e indicação de próxima página.</returns>
    public async Task<SavingsTransferPage> ListAvailableTransfersAsync(int page, CancellationToken cancellationToken)
    {
        var transfers = await WithAccounts(context.PersonalTransactions.AsNoTracking())
            .Where(transfer => transfer.Type == TransactionType.Transfer &&
                !context.PersonalSavingsContributions.Any(contribution => contribution.TransferId == transfer.Id))
            .OrderByDescending(transfer => transfer.TransactionDate).ThenByDescending(transfer => transfer.Id)
            .Skip((page - 1) * TransferPageSize).Take(TransferPageSize + 1).ToListAsync(cancellationToken);
        return new(transfers.Take(TransferPageSize).Select(MapTransfer).ToList(), transfers.Count > TransferPageSize);
    }

    /// <summary>Registra ou corrige um aporte em uma meta do espaço autenticado.</summary>
    /// <param name="goalId">Identificador interno da meta.</param>
    /// <param name="id">Identificador do aporte, reutilizado nas tentativas de registro.</param>
    /// <param name="request">Valor explícito e transferência opcional.</param>
    /// <param name="version">Versão da consulta do aporte para correções.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Aporte persistido e sua versão.</returns>
    public async Task<SavingsContributionResponse> SaveAsync(int goalId, Guid id, SavingsContributionRequest request,
        Guid? version, CancellationToken cancellationToken)
    {
        await EnsureGoalAsync(goalId, cancellationToken);
        var contribution = await WithTransferDetails(ForGoal(goalId))
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        bool creating = contribution is null;
        if (creating && version.HasValue)
        {
            throw new NotFoundException("Aporte não encontrado.");
        }

        if (contribution is not null)
        {
            if (contribution.CancelledAt is not null)
            {
                throw ContributionCancelled();
            }

            if ((version is null || version == contribution.Version) && Matches(contribution, request))
            {
                return Map(contribution);
            }

            if (version != contribution.Version)
            {
                throw ContributionChanged();
            }
        }

        Transaction? transfer = null;
        if (request.TransferId is int transferId)
        {
            transfer = await WithAccounts(context.PersonalTransactions).SingleOrDefaultAsync(
                item => item.Id == transferId && item.Type == TransactionType.Transfer, cancellationToken)
                ?? throw new NotFoundException("Transferência própria não encontrada.");

            if (await context.PersonalSavingsContributions.AnyAsync(item =>
                item.TransferId == transferId && (item.GoalId != goalId || item.Id != id), cancellationToken))
            {
                throw TransferInUse();
            }
        }

        contribution ??= new SavingsContribution
        {
            WorkspaceId = context.WorkspaceId,
            GoalId = goalId,
            Id = id,
            CreatedAt = clock.GetUtcNow()
        };
        contribution.Amount = request.Amount;
        contribution.TransferId = request.TransferId;
        contribution.Transfer = transfer;
        contribution.Version = Guid.NewGuid();
        if (creating)
        {
            context.SavingsContributions.Add(contribution);
        }

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw ContributionChanged();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: SavingsContributionConfiguration.PrimaryKeyName
                or SavingsContributionConfiguration.TransferIndexName } postgres)
        {
            if (creating)
            {
                var persisted = await WithTransferDetails(ForGoal(goalId).AsNoTracking())
                    .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
                if (persisted?.CancelledAt is not null)
                {
                    throw ContributionCancelled();
                }
                if (persisted is not null && Matches(persisted, request))
                {
                    return Map(persisted);
                }
            }

            throw postgres.ConstraintName == SavingsContributionConfiguration.TransferIndexName
                ? TransferInUse() : ContributionChanged();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: SavingsContributionConfiguration.TransferForeignKeyName
                or SavingsContributionConfiguration.TransferWorkspaceForeignKeyName })
        {
            throw new NotFoundException("Transferência própria não encontrada.");
        }

        return Map(contribution);
    }

    /// <summary>Cancela um aporte, preserva o registro e libera a transferência vinculada.</summary>
    /// <param name="goalId">Identificador interno da meta.</param>
    /// <param name="id">Identificador interno do aporte.</param>
    /// <param name="version">Versão retornada pela última consulta.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Operação concluída quando o aporte está cancelado.</returns>
    public async Task CancelAsync(int goalId, Guid id, Guid version, CancellationToken cancellationToken)
    {
        var contribution = await ForGoal(goalId).SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException("Aporte não encontrado.");
        if (contribution.CancelledAt is not null)
        {
            return;
        }
        if (contribution.Version != version)
        {
            throw ContributionChanged();
        }

        contribution.CancelledAt = clock.GetUtcNow();
        contribution.TransferId = null;
        contribution.Version = Guid.NewGuid();
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw ContributionChanged();
        }
    }

    private IQueryable<SavingsContribution> ForGoal(int goalId) =>
        context.PersonalSavingsContributions.Where(contribution => contribution.GoalId == goalId);

    private static IQueryable<SavingsContribution> WithTransferDetails(IQueryable<SavingsContribution> contributions) =>
        contributions.Include(item => item.Transfer).ThenInclude(transfer => transfer!.Account)
            .Include(item => item.Transfer).ThenInclude(transfer => transfer!.DestinationAccount);

    private static IQueryable<Transaction> WithAccounts(IQueryable<Transaction> transfers) =>
        transfers.Include(transfer => transfer.Account).Include(transfer => transfer.DestinationAccount);

    private async Task EnsureGoalAsync(int goalId, CancellationToken cancellationToken)
    {
        if (!await context.PersonalSavingsGoals.AnyAsync(goal => goal.Id == goalId, cancellationToken))
        {
            throw new NotFoundException("Meta não encontrada.");
        }
    }

    private static bool Matches(SavingsContribution contribution, SavingsContributionRequest request) =>
        contribution.Amount == request.Amount && contribution.TransferId == request.TransferId;

    private static ConflictException ContributionChanged() => new("O aporte foi alterado. Consulte os dados atuais.");

    private static ConflictException ContributionCancelled() => new("O aporte foi cancelado.");

    private static ConflictException TransferInUse() => new("A transferência já está vinculada a outro aporte.");

    private static SavingsContributionResponse Map(SavingsContribution contribution) =>
        new(contribution.Id, SavingsGoalService.FormatAmount(contribution.Amount),
            contribution.Transfer is { } transfer ? MapTransfer(transfer) : null, contribution.Version, contribution.CancelledAt);

    private static SavingsTransferResponse MapTransfer(Transaction transfer) =>
        new(transfer.Id, transfer.Description, transfer.TransactionDate!.Value, SavingsGoalService.FormatAmount(transfer.Amount),
            transfer.Account!.Name, transfer.DestinationAccount!.Name);
}
