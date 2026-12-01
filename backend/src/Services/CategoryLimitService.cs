using System.Globalization;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Data.Configurations;
using HouseholdExpenseManager.Api.DTOs.CategoryLimit.Request;
using HouseholdExpenseManager.Api.DTOs.CategoryLimit.Response;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HouseholdExpenseManager.Api.Services;

/// <inheritdoc />
public sealed class CategoryLimitService(AppDbContext context) : ICategoryLimitService
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<CategoryLimitResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        List<CategoryLimit> limits = await context.PersonalCategoryLimits
            .AsNoTracking()
            .Include(limit => limit.Category)
            .OrderBy(limit => limit.Category.NormalizedName)
            .ToListAsync(cancellationToken);
        return limits.Select(MapResponse).ToList();
    }

    /// <inheritdoc />
    public async Task<CategoryLimitUsageResponse> GetMonthlyUsageAsync(DateOnly month, CancellationToken cancellationToken)
    {
        IQueryable<MonthlyLedgerTotal> expenses = LedgerQueries.MonthlyTotals(
            LedgerQueries.ForMonths(context, month, month)
                .Where(entry => entry.Type == TransactionType.Expense && entry.CategoryId != null));

        var consumption = await (
            from limit in context.PersonalCategoryLimits.AsNoTracking()
            join expense in expenses on limit.CategoryId equals expense.CategoryId into categoryExpenses
            from expense in categoryExpenses.DefaultIfEmpty()
            orderby limit.Category.NormalizedName
            select new
            {
                limit.CategoryId,
                CategoryName = limit.Category.Name,
                limit.Amount,
                limit.Version,
                Spent = (decimal?)expense!.Amount ?? 0m
            }).ToListAsync(cancellationToken);

        return new(month, consumption.Select(item => new CategoryLimitUsageItemResponse(
            item.CategoryId,
            item.CategoryName,
            FormatDecimal(item.Amount),
            FormatDecimal(item.Spent),
            FormatDecimal(Math.Max(item.Amount - item.Spent, 0m)),
            FormatDecimal(Math.Max(item.Spent - item.Amount, 0m)),
            item.Version)).ToList());
    }

    /// <inheritdoc />
    public async Task<CategoryLimitResponse> GetAsync(int categoryId, CancellationToken cancellationToken)
    {
        return MapResponse(await GetExistingLimitAsync(categoryId, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<CategoryLimitResponse> CreateAsync(
        CreateCategoryLimitRequest request, CancellationToken cancellationToken)
    {
        Category category = await context.PersonalCategories
            .SingleOrDefaultAsync(candidate => candidate.Id == request.CategoryId, cancellationToken)
            ?? throw new NotFoundException("Categoria não encontrada.");
        CategoryLimit limit = new()
        {
            WorkspaceId = category.WorkspaceId,
            CategoryId = category.Id,
            Category = category,
            Amount = request.Amount
        };
        context.CategoryLimits.Add(limit);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: CategoryLimitConfiguration.PrimaryKeyName
            })
        {
            context.Entry(limit).State = EntityState.Detached;
            throw new ConflictException("Já existe um limite para essa categoria.");
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.ForeignKeyViolation,
                ConstraintName: CategoryLimitConfiguration.CategoryForeignKeyName
            })
        {
            context.Entry(limit).State = EntityState.Detached;
            throw new NotFoundException("Categoria não encontrada.");
        }

        return MapResponse(limit);
    }

    /// <inheritdoc />
    public async Task<CategoryLimitResponse> UpdateAsync(
        int categoryId, UpdateCategoryLimitRequest request, Guid version, CancellationToken cancellationToken)
    {
        CategoryLimit limit = await GetExistingLimitAsync(categoryId, cancellationToken);
        EnsureVersion(limit, version);
        limit.Amount = request.Amount;
        limit.Version = Guid.NewGuid();
        await SaveExistingLimitAsync(cancellationToken);
        return MapResponse(limit);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(int categoryId, Guid version, CancellationToken cancellationToken)
    {
        CategoryLimit limit = await GetExistingLimitAsync(categoryId, cancellationToken);
        EnsureVersion(limit, version);
        context.CategoryLimits.Remove(limit);
        await SaveExistingLimitAsync(cancellationToken);
    }

    private async Task<CategoryLimit> GetExistingLimitAsync(int categoryId, CancellationToken cancellationToken)
    {
        return await context.PersonalCategoryLimits.Include(limit => limit.Category)
            .SingleOrDefaultAsync(limit => limit.CategoryId == categoryId, cancellationToken)
            ?? throw new NotFoundException("Limite da categoria não encontrado.");
    }

    private static void EnsureVersion(CategoryLimit limit, Guid version)
    {
        if (limit.Version != version)
        {
            throw new ConflictException("O limite foi alterado durante a operação. Consulte o limite atual.");
        }
    }

    private async Task SaveExistingLimitAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("O limite foi alterado durante a operação. Consulte o limite atual.");
        }
    }

    private static CategoryLimitResponse MapResponse(CategoryLimit limit)
    {
        return new(
            limit.CategoryId,
            limit.Category.Name,
            FormatDecimal(limit.Amount),
            limit.Version);
    }

    private static string FormatDecimal(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}
