using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.DTOs.Transaction.Request;
using HouseholdExpenseManager.Api.DTOs.Transaction.Response;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Services;
using HouseholdExpenseManager.Api.Tests.Fixtures;
using Xunit;

namespace HouseholdExpenseManager.Api.Tests.Services;

public sealed class MonthlyInsightsTests
{
    [Fact]
    public async Task InsightsMatchConsolidatedHistoryAndFollowRecategorization()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        Account wallet = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Carteira" };
        Account reserve = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Reserva" };
        Category market = CreateCategory("Mercado");
        Category transport = CreateCategory("Transporte");
        DateOnly january = new(2027, 1, 1);
        Transaction unclassified = Entry(reserve, january.AddDays(30), 5.10m);
        unclassified.Origin = null; // Simula um lançamento que não foi cadastrado manualmente.
        context.Categories.Add(transport);
        context.Transactions.AddRange(
            Entry(wallet, january.AddDays(-1), 20.10m, market),
            Entry(wallet, january, 30.35m, market),
            unclassified,
            Entry(reserve, january, 100.00m, market, TransactionType.Income),
            Entry(wallet, january, 60m, type: TransactionType.Transfer, destination: reserve),
            Entry(wallet, january.AddMonths(1), 500m, market));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        TransactionService service = new(context);

        MonthlyInsightsResponse insights = await service.GetMonthlyInsightsAsync(january, default);
        MonthlyHistoryResponse history = await service.GetPagedHistoryAsync(
            new HistoryQuery { Month = january, PageSize = 1 }, default);
        MonthlyHistoryResponse unclassifiedHistory = await service.GetPagedHistoryAsync(
            new HistoryQuery { Month = january, Type = TransactionType.Expense, Uncategorized = true }, default);

        Assert.Equal(4, history.TotalCount);
        Assert.Equal("100.00", insights.IncomeDecimal);
        Assert.Equal("35.45", insights.ExpenseDecimal);
        Assert.Equal("64.55", insights.NetMovementDecimal);
        Assert.Equal(history.IncomeDecimal, insights.IncomeDecimal);
        Assert.Equal(history.ExpenseDecimal, insights.ExpenseDecimal);
        Assert.Equal(history.NetMovementDecimal, insights.NetMovementDecimal);
        Assert.Equal("5.10", insights.UncategorizedExpenseDecimal);
        Assert.Equal(unclassifiedHistory.ExpenseDecimal, insights.UncategorizedExpenseDecimal);
        Assert.Equal(new MonthlyCategorySpendingResponse(market.Id, market.Name, "30.35"),
            Assert.Single(insights.Categories));
        MonthlySpendingComparisonResponse comparison = Assert.IsType<MonthlySpendingComparisonResponse>(insights.Comparison);
        Assert.Equal(new DateOnly(2026, 12, 1), comparison.PreviousMonth);
        Assert.Equal(new MonthlyCategoryChangeResponse(market.Id, market.Name, "30.35", "20.10", "10.25"),
            Assert.Single(comparison.LargestIncreases));

        await service.SetCategoryAsync(unclassified.Id, new SetTransactionCategoryRequest(transport.Id), default);
        MonthlyInsightsResponse recategorized = await service.GetMonthlyInsightsAsync(january, default);
        MonthlyHistoryResponse categoryHistory = await service.GetPagedHistoryAsync(
            new HistoryQuery { Month = january, Type = TransactionType.Expense, CategoryId = transport.Id }, default);
        Assert.Equal(insights.ExpenseDecimal, recategorized.ExpenseDecimal);
        Assert.Equal("0.00", recategorized.UncategorizedExpenseDecimal);
        Assert.Equal(categoryHistory.ExpenseDecimal,
            Assert.Single(recategorized.Categories, category => category.CategoryId == transport.Id).ExpenseDecimal);
        Assert.Equal(new MonthlyCategoryChangeResponse(transport.Id, transport.Name, "5.10", "0.00", "5.10"),
            Assert.Single(recategorized.Comparison!.CategoryChanges, category => category.CategoryId == transport.Id));
    }

    [Fact]
    public async Task InsightsReturnZeroForEmptyMonthAndSkipComparisonWithoutFinancialActivity()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        DateOnly month = new(2026, 10, 1);
        Account wallet = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Carteira" };
        Account reserve = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Reserva" };
        context.Transactions.AddRange(
            Entry(wallet, month.AddDays(-1), 25m, type: TransactionType.Transfer, destination: reserve),
            Entry(wallet, month, 1.25m));
        await context.SaveChangesAsync();
        TransactionService service = new(context);

        MonthlyInsightsResponse current = await service.GetMonthlyInsightsAsync(month, default);
        MonthlyInsightsResponse empty = await service.GetMonthlyInsightsAsync(month.AddMonths(1), default);

        Assert.Equal("1.25", current.UncategorizedExpenseDecimal);
        Assert.Null(current.Comparison);
        Assert.Equal("0.00", empty.IncomeDecimal);
        Assert.Equal("0.00", empty.ExpenseDecimal);
        Assert.Equal("0.00", empty.NetMovementDecimal);
        Assert.Equal("0.00", empty.UncategorizedExpenseDecimal);
        Assert.Empty(empty.Categories);
        Assert.Null(empty.Comparison);
        Assert.Null((await service.GetMonthlyInsightsAsync(DateOnly.MinValue, default)).Comparison);
    }

    [Fact]
    public async Task InsightsRankOnlyTheThreeLargestIncreasesInStableOrder()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        DateOnly month = new(2026, 11, 1);
        Account account = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Carteira" };
        Category first = CreateCategory("Mercado");
        Category second = CreateCategory("Lazer");
        Category tied = CreateCategory("Saúde");
        Category fourth = CreateCategory("Moradia");
        Category decreased = CreateCategory("Transporte");
        Category unchanged = CreateCategory("Assinaturas");
        context.Transactions.AddRange(
            Entry(account, month, 10m, first),
            Entry(account, month, 5m, second),
            Entry(account, month, 5m, tied),
            Entry(account, month, 3m, fourth),
            Entry(account, month.AddDays(-1), 1m, decreased),
            Entry(account, month.AddDays(-1), 1m, unchanged),
            Entry(account, month, 1m, unchanged));
        await context.SaveChangesAsync();

        MonthlyInsightsResponse insights = await new TransactionService(context).GetMonthlyInsightsAsync(month, default);

        MonthlySpendingComparisonResponse comparison = Assert.IsType<MonthlySpendingComparisonResponse>(insights.Comparison);
        Assert.Equal(6, comparison.CategoryChanges.Count);
        Assert.Equal(new[] { first.Id, Math.Min(second.Id, tied.Id), Math.Max(second.Id, tied.Id) },
            comparison.LargestIncreases.Select(category => category.CategoryId));
        Assert.Equal("-1.00", Assert.Single(comparison.CategoryChanges, category => category.CategoryId == decreased.Id).ChangeDecimal);
        Assert.Equal("0.00", Assert.Single(comparison.CategoryChanges, category => category.CategoryId == unchanged.Id).ChangeDecimal);
    }

    private static Category CreateCategory(string name) => new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = name, NormalizedName = name.ToUpperInvariant() };

    private static Transaction Entry(
        Account account,
        DateOnly date,
        decimal amount,
        Category? category = null,
        TransactionType type = TransactionType.Expense,
        Account? destination = null) => new()
    {
        WorkspaceId = account.WorkspaceId,
        Account = account,
        TransactionDate = date,
        Amount = amount,
        Category = category,
        Type = type,
        DestinationAccount = destination,
        Description = "Lançamento fictício",
        Origin = TransactionOrigin.Manual
    };
}
