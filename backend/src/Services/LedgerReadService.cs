using System.Data;
using System.Globalization;
using Eora.Api.Data;
using Eora.Api.DTOs.Transaction.Request;
using Eora.Api.DTOs.Transaction.Response;
using Eora.Api.Entities;
using Eora.Api.Enums;
using Eora.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Eora.Api.Services;

/// <inheritdoc />
public sealed class LedgerReadService(AppDbContext context) : ILedgerReadService
{
    /// <inheritdoc />
    public Task<int[]> GetLedgerMonthsAsync(int year, CancellationToken cancellationToken)
        => LedgerQueries.ForMonths(context, new DateOnly(year, 1, 1), new DateOnly(year, 12, 1))
            .Select(t => (t.ReviewedBillingMonth ?? t.BillingDueDate ?? t.BillingForecastMonth ?? t.TransactionDate)!.Value.Month)
            .Distinct().OrderBy(month => month).ToArrayAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<MonthlyInsightsResponse> GetMonthlyInsightsAsync(DateOnly month, CancellationToken cancellationToken)
    {
        DateOnly previousMonth = month == DateOnly.MinValue ? month : month.AddMonths(-1);
        List<MonthlyLedgerTotal> monthlyTotals = await LedgerQueries
            .MonthlyTotals(LedgerQueries.ForMonths(context, previousMonth, month))
            .ToListAsync(cancellationToken);
        ILookup<bool, MonthlyLedgerTotal> totalsByPeriod = monthlyTotals
            .ToLookup(total => total.Year == month.Year && total.Month == month.Month);
        IEnumerable<MonthlyLedgerTotal> totals = totalsByPeriod[true];
        decimal income = totals.Where(total => total.Type == TransactionType.Income).Sum(total => total.Amount);
        List<MonthlyLedgerTotal> expenses = totals.Where(total => total.Type == TransactionType.Expense).ToList();
        decimal expense = expenses.Sum(total => total.Amount);
        decimal uncategorizedExpense = expenses.Where(total => total.CategoryId == null).Sum(total => total.Amount);

        return new MonthlyInsightsResponse(
            month,
            FormatDecimal(income),
            FormatDecimal(expense),
            FormatDecimal(income - expense),
            FormatDecimal(uncategorizedExpense),
            expenses.Where(total => total.CategoryId.HasValue)
                .OrderBy(total => total.CategoryId)
                .Select(total => new MonthlyCategorySpendingResponse(
                    total.CategoryId!.Value,
                    total.CategoryName!,
                    FormatDecimal(total.Amount)))
                .ToList(),
            BuildSpendingComparison(previousMonth, totals, totalsByPeriod[false]));
    }

    private static MonthlySpendingComparisonResponse? BuildSpendingComparison(
        DateOnly previousMonth,
        IEnumerable<MonthlyLedgerTotal> currentTotals,
        IEnumerable<MonthlyLedgerTotal> previousTotals)
    {
        if (!currentTotals.Any() || !previousTotals.Any())
        {
            return null;
        }

        var categoryChanges = currentTotals.Select(total => (Total: total, IsCurrentMonth: true))
            .Concat(previousTotals.Select(total => (Total: total, IsCurrentMonth: false)))
            .Where(entry => entry.Total.CategoryId.HasValue)
            .GroupBy(entry => entry.Total.CategoryId!.Value)
            .OrderBy(group => group.Key)
            .Select(group =>
            {
                decimal current = group.Where(entry => entry.IsCurrentMonth).Sum(entry => entry.Total.Amount);
                decimal previous = group.Where(entry => !entry.IsCurrentMonth).Sum(entry => entry.Total.Amount);
                decimal change = current - previous;
                return (Change: change, Response: new MonthlyCategoryChangeResponse(
                    group.Key,
                    group.First().Total.CategoryName!,
                    FormatDecimal(current),
                    FormatDecimal(previous),
                    FormatDecimal(change)));
            })
            .ToList();

        return new MonthlySpendingComparisonResponse(
            previousMonth,
            categoryChanges.Select(category => category.Response).ToList(),
            categoryChanges.Where(category => category.Change > 0m)
                .OrderByDescending(category => category.Change)
                .ThenBy(category => category.Response.CategoryId)
                .Take(3)
                .Select(category => category.Response)
                .ToList());
    }

    private static string FormatDecimal(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    /// <inheritdoc />
    public async Task<MonthlyHistoryResponse> GetPagedHistoryAsync(HistoryQuery query, CancellationToken cancellationToken)
    {
        await using var snapshot = context.Database.IsRelational()
            ? await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken)
            : null;
        IQueryable<Transaction> history = QueryHistory(query.Month, query.AccountId, query.Stricken);
        if (query.PendingCategoryReview)
        {
            history = history.Where(transaction => transaction.Type == TransactionType.Expense &&
                transaction.Origin == null && !transaction.CategoryManuallySet &&
                context.IngestionMovementReferences.Any(reference => reference.WorkspaceId == context.WorkspaceId &&
                    reference.TransactionId == transaction.Id));
        }
        if (query.Type is TransactionType type)
        {
            history = history.Where(transaction => transaction.Type == type);
        }

        if (query.CategoryId is int categoryId)
        {
            history = history.Where(transaction => transaction.CategoryId == categoryId);
        }
        else if (query.Uncategorized)
        {
            history = history.Where(transaction => transaction.CategoryId == null);
        }

        int? accountId = query.AccountId;
        var totals = await history.GroupBy(_ => 1)
            .Select(group => new
            {
                Count = group.Count(),
                Income = group.Sum(transaction => transaction.Type == TransactionType.Income ? transaction.Amount : 0m),
                Expense = group.Sum(transaction => transaction.Type == TransactionType.Expense &&
                    (transaction.ReviewedBillingMonth != null || transaction.BillingDueDate != null ||
                        transaction.Account!.Kind != IngestionAccountKind.CreditCard)
                        ? transaction.Amount : 0m),
                Transfers = group.Sum(transaction =>
                    accountId != null && transaction.Type == TransactionType.Transfer
                        ? transaction.DestinationAccountId == accountId ? transaction.Amount : -transaction.Amount
                        : 0m)
            })
            .SingleOrDefaultAsync(cancellationToken);

        int count = totals?.Count ?? 0;
        int lastPage = count == 0 ? 1 : (count - 1) / query.PageSize + 1;
        int page = Math.Min(query.Page, lastPage);
        List<AccountTransactionResponse> items = await LedgerQueries.ProjectHistory(context,
            OrderHistory(history).Skip((page - 1) * query.PageSize).Take(query.PageSize))
            .ToListAsync(cancellationToken);
        if (snapshot is not null)
        {
            await snapshot.CommitAsync(cancellationToken);
        }

        if (query.Stricken) return new(items, page, query.PageSize, count, "0.00", "0.00", "0.00");
        decimal income = totals?.Income ?? 0m;
        decimal expense = totals?.Expense ?? 0m;
        decimal netMovement = income - expense + (totals?.Transfers ?? 0m);
        return new MonthlyHistoryResponse(items, page, query.PageSize, count,
            income.ToString("0.00", CultureInfo.InvariantCulture),
            expense.ToString("0.00", CultureInfo.InvariantCulture),
            netMovement.ToString("0.00", CultureInfo.InvariantCulture));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AccountTransactionResponse>> GetHistoryAsync(
        DateOnly month, CancellationToken cancellationToken, TransactionPageQuery? query = null)
    {
        query ??= new();
        return await LedgerQueries.ProjectHistory(context, OrderHistory(QueryHistory(month, null))
            .Skip(query.GetOffset())
            .Take(query.PageSize))
            .ToListAsync(cancellationToken);
    }

    private IQueryable<Transaction> QueryHistory(DateOnly month, int? accountId, bool stricken = false)
    {
        IQueryable<Transaction> history = LedgerQueries.ForMonths(context, month, month, stricken);
        return accountId.HasValue
            ? history.Where(transaction => transaction.AccountId == accountId || transaction.DestinationAccountId == accountId)
            : history;
    }

    private static IOrderedQueryable<Transaction> OrderHistory(IQueryable<Transaction> history)
    {
        return history.OrderByDescending(transaction => transaction.TransactionDate)
            .ThenByDescending(transaction => transaction.Id);
    }
}
