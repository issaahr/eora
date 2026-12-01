using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Data.Configurations;
using HouseholdExpenseManager.Api.DTOs.SavingsGoal;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HouseholdExpenseManager.Api.Services;

public sealed class SavingsGoalService(AppDbContext context, TimeProvider clock)
{
    private static readonly TimeZoneInfo Fortaleza = TimeZoneInfo.FindSystemTimeZoneById("America/Fortaleza");
    private const decimal CentsPerReal = 100m;

    /// <summary>Lista metas e o progresso atual do espaço autenticado.</summary>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Metas ordenadas por prazo.</returns>
    public async Task<IReadOnlyList<SavingsGoalResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var goals = await WithProgress(context.PersonalSavingsGoals.OrderBy(goal => goal.TargetDate).ThenBy(goal => goal.Id))
            .ToListAsync(cancellationToken);
        var today = Today();
        return goals.Select(item => Map(item.Goal, item.Reserved, today)).ToList();
    }

    /// <summary>Consulta uma meta do espaço autenticado.</summary>
    /// <param name="id">Identificador da meta.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Meta e progresso atual.</returns>
    public async Task<SavingsGoalResponse> GetAsync(int id, CancellationToken cancellationToken)
    {
        var item = await WithProgress(context.PersonalSavingsGoals.Where(goal => goal.Id == id)).SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Meta não encontrada.");
        return Map(item.Goal, item.Reserved, Today());
    }

    /// <summary>Cadastra uma meta no espaço autenticado.</summary>
    /// <param name="request">Nome, valor-alvo e prazo.</param>
    /// <param name="creationKey">Identificador reutilizado nas tentativas do mesmo cadastro.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Meta cadastrada.</returns>
    public async Task<SavingsGoalResponse> CreateAsync(
        SavingsGoalRequest request, Guid creationKey, CancellationToken cancellationToken)
    {
        string hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            Name = request.Name.Trim(),
            Amount = FormatAmount(request.TargetAmount),
            request.TargetDate
        })));
        var existing = await ReplayCreationAsync(creationKey, hash, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var goal = new SavingsGoal
        {
            WorkspaceId = context.WorkspaceId,
            CreationKey = creationKey,
            CreationRequestHash = hash
        };
        Apply(goal, request);
        context.SavingsGoals.Add(goal);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: SavingsGoalConfiguration.CreationKeyIndexName })
        {
            context.Entry(goal).State = EntityState.Detached;
            return await ReplayCreationAsync(creationKey, hash, cancellationToken) ?? throw CreationKeyConflict();
        }
        return Map(goal, 0m, Today());
    }

    private async Task<SavingsGoalResponse?> ReplayCreationAsync(Guid creationKey, string hash, CancellationToken cancellationToken)
    {
        var item = await WithProgress(context.PersonalSavingsGoals.Where(goal => goal.CreationKey == creationKey))
            .SingleOrDefaultAsync(cancellationToken);
        if (item is null)
        {
            return null;
        }
        if (item.Goal.CreationRequestHash != hash)
        {
            throw CreationKeyConflict();
        }
        return Map(item.Goal, item.Reserved, Today());
    }

    private static ConflictException CreationKeyConflict() =>
        new("A chave de cadastro já foi usada com outros dados.");

    /// <summary>Altera os dados de uma meta do espaço autenticado.</summary>
    /// <param name="id">Identificador da meta.</param>
    /// <param name="request">Nome, valor-alvo e prazo atualizados.</param>
    /// <param name="version">Versão retornada pela última consulta.</param>
    /// <param name="cancellationToken">Sinal de cancelamento.</param>
    /// <returns>Meta atualizada.</returns>
    public async Task<SavingsGoalResponse> UpdateAsync(
        int id, SavingsGoalRequest request, Guid version, CancellationToken cancellationToken)
    {
        var goal = await FindAsync(id, cancellationToken);
        if (goal.Version != version)
        {
            throw GoalChanged();
        }

        Apply(goal, request);
        goal.Version = Guid.NewGuid();
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw GoalChanged();
        }

        return await GetAsync(id, cancellationToken);
    }

    private static IQueryable<GoalWithProgress> WithProgress(IQueryable<SavingsGoal> goals) => goals.AsNoTracking()
        .Select(goal => new GoalWithProgress(goal, goal.Contributions
            .Where(contribution => contribution.CancelledAt == null).Sum(contribution => contribution.Amount)));

    private sealed record GoalWithProgress(SavingsGoal Goal, decimal Reserved);

    private async Task<SavingsGoal> FindAsync(int id, CancellationToken cancellationToken)
        => await context.PersonalSavingsGoals.SingleOrDefaultAsync(goal => goal.Id == id, cancellationToken)
            ?? throw new NotFoundException("Meta não encontrada.");

    private DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Fortaleza).DateTime);

    private static void Apply(SavingsGoal goal, SavingsGoalRequest request)
    {
        goal.Name = request.Name.Trim();
        goal.TargetAmount = request.TargetAmount;
        goal.TargetDate = request.TargetDate;
    }

    private static ConflictException GoalChanged() => new("A meta foi alterada. Consulte os dados atuais.");

    private static SavingsGoalResponse Map(SavingsGoal goal, decimal reserved, DateOnly today)
    {
        decimal remaining = Math.Max(goal.TargetAmount - reserved, 0m);
        var status = remaining == 0m ? SavingsGoalStatus.Reached
            : goal.TargetDate < today ? SavingsGoalStatus.Overdue : SavingsGoalStatus.Active;
        int months = (goal.TargetDate.Year - today.Year) * 12 + goal.TargetDate.Month - today.Month + 1;
        string? monthly = status switch
        {
            SavingsGoalStatus.Reached => FormatAmount(0m),
            SavingsGoalStatus.Active => FormatAmount(decimal.Ceiling(remaining * CentsPerReal / months) / CentsPerReal),
            _ => null
        };

        return new(goal.Id, goal.Name, FormatAmount(goal.TargetAmount), goal.TargetDate, FormatAmount(reserved),
            status == SavingsGoalStatus.Reached ? 100m : Math.Min(99.99m, decimal.Round(reserved / goal.TargetAmount * 100m, 2)),
            FormatAmount(remaining), monthly, status, goal.Version);
    }

    internal static string FormatAmount(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}
