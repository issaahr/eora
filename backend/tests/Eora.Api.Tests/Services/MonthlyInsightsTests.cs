using Eora.Api.Data;
using Eora.Api.DTOs.CategoryLimit.Response;
using Eora.Api.DTOs.Transaction.Request;
using Eora.Api.DTOs.Transaction.Response;
using Eora.Api.Entities;
using Eora.Api.Enums;
using Eora.Api.Services;
using Eora.Api.Tests.Fixtures;
using Xunit;

namespace Eora.Api.Tests.Services;

public sealed class MonthlyInsightsTests
{
    [Fact]
    public async Task CardChargesFollowTheirOwnBillInLimitsInsightsAndHistory()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        Account card = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Cartão fictício" };
        Account bank = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Conta fictícia" };
        Category market = CreateCategory("Mercado");
        DateOnly purchaseDate = new(2026, 12, 30);
        DateOnly january = new(2027, 1, 1);
        context.CategoryLimits.Add(new CategoryLimit { WorkspaceId = market.WorkspaceId, Category = market, Amount = 500m });
        Transaction purchase = Entry(card, purchaseDate, 50.25m, market);
        purchase.BillingDueDate = january.AddDays(9);
        purchase.Origin = null;
        context.Transactions.Add(purchase);
        foreach (int installment in Enumerable.Range(0, 3))
        {
            Transaction charge = Entry(card, purchaseDate, 300m, market);
            charge.BillingDueDate = january.AddMonths(installment).AddDays(9);
            charge.Origin = null;
            context.Transactions.Add(charge);
        }
        context.Transactions.Add(Entry(bank, january.AddDays(9), 350.25m, market, TransactionType.Transfer, card));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var ledger = new LedgerReadService(context);
        Assert.Empty(await ledger.GetLedgerMonthsAsync(2026, default));
        Assert.Equal(new[] { 1, 2, 3 }, await ledger.GetLedgerMonthsAsync(2027, default));

        CategoryLimitService limits = new(context);
        TransactionService transactions = new(context);
        foreach ((DateOnly month, string expected) in new[]
        {
            (january.AddMonths(-1), "0.00"), (january, "350.25"),
            (january.AddMonths(1), "300.00"), (january.AddMonths(2), "300.00"), (january.AddMonths(3), "0.00")
        })
        {
            var limit = Assert.Single((await limits.GetMonthlyUsageAsync(month, default)).Items);
            var insights = await new LedgerReadService(context).GetMonthlyInsightsAsync(month, default);
            var history = await new LedgerReadService(context).GetPagedHistoryAsync(
                new HistoryQuery { Month = month, AccountId = card.Id, Type = TransactionType.Expense }, default);
            Assert.Equal(expected, limit.SpentDecimal);
            Assert.Equal(expected, insights.ExpenseDecimal);
            Assert.Equal(expected, history.ExpenseDecimal);
            if (expected == "0.00") Assert.Empty(history.Items);
            Assert.All(history.Items, item =>
            {
                Assert.Equal(purchaseDate, item.TransactionDate);
                Assert.Equal(month.AddDays(9), item.BillingDueDate);
            });
        }

        var february = await new LedgerReadService(context).GetMonthlyInsightsAsync(january.AddMonths(1), default);
        Assert.Equal(january, february.Comparison?.PreviousMonth);
        Assert.Equal("350.25", Assert.Single(february.Comparison!.CategoryChanges).PreviousExpenseDecimal);
    }

    [Fact]
    public async Task LimitUsageMatchesMonthlyInsightsAndFollowsRecategorization()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        Account wallet = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Carteira" };
        Account reserve = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Reserva" };
        Category market = CreateCategory("Mercado");
        Category transport = CreateCategory("Transporte");
        DateOnly month = new(2027, 1, 1);
        CategoryLimit marketLimit = new() { WorkspaceId = market.WorkspaceId, Category = market, Amount = 500m };
        CategoryLimit transportLimit = new() { WorkspaceId = transport.WorkspaceId, Category = transport, Amount = 200m };
        context.CategoryLimits.AddRange(
            marketLimit, transportLimit);
        context.Transactions.AddRange(
            Entry(wallet, month.AddDays(-1), 90m, market),
            Entry(wallet, month.AddDays(30), 450.01m, market),
            Entry(wallet, month, 10m),
            Entry(wallet, month, 60m, market, TransactionType.Income),
            Entry(wallet, month, 70m, market, TransactionType.Transfer, reserve));
        await context.SaveChangesAsync();

        CategoryLimitService limits = new(context);
        TransactionService transactions = new(context);
        CategoryLimitUsageResponse initial = await limits.GetMonthlyUsageAsync(month, default);
        Assert.Equal(month, initial.Month);
        Assert.Collection(initial.Items,
            item => Assert.Equal(new CategoryLimitUsageItemResponse(
                market.Id, "Mercado", "500.00", "450.01", "49.99", "0.00", marketLimit.Version), item),
            item => Assert.Equal(new CategoryLimitUsageItemResponse(
                transport.Id, "Transporte", "200.00", "0.00", "200.00", "0.00", transportLimit.Version), item));

        Transaction imported = Entry(reserve, month, 100.02m, market);
        imported.Origin = null;
        context.Transactions.Add(imported);
        await context.SaveChangesAsync();
        CategoryLimitUsageItemResponse exceeded = (await limits.GetMonthlyUsageAsync(month, default)).Items[0];
        Assert.Equal(new CategoryLimitUsageItemResponse(
            market.Id, "Mercado", "500.00", "550.03", "0.00", "50.03", marketLimit.Version), exceeded);

        await transactions.SetCategoryAsync(imported.Id, new SetTransactionCategoryRequest(transport.Id), default);
        CategoryLimitUsageResponse moved = await limits.GetMonthlyUsageAsync(month, default);
        MonthlyInsightsResponse insights = await new LedgerReadService(context).GetMonthlyInsightsAsync(month, default);
        Assert.Equal("450.01", moved.Items[0].SpentDecimal);
        Assert.Equal("100.02", moved.Items[1].SpentDecimal);
        foreach (CategoryLimitUsageItemResponse item in moved.Items)
        {
            Assert.Equal(Assert.Single(insights.Categories, category => category.CategoryId == item.CategoryId).ExpenseDecimal,
                item.SpentDecimal);
        }

        CategoryLimitUsageResponse nextMonth = await limits.GetMonthlyUsageAsync(month.AddMonths(1), default);
        Assert.All(nextMonth.Items, item =>
        {
            Assert.Equal("0.00", item.SpentDecimal);
            Assert.Equal(item.AmountDecimal, item.RemainingDecimal);
            Assert.Equal("0.00", item.ExceededDecimal);
        });
    }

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

        MonthlyInsightsResponse insights = await new LedgerReadService(context).GetMonthlyInsightsAsync(january, default);
        MonthlyHistoryResponse history = await new LedgerReadService(context).GetPagedHistoryAsync(
            new HistoryQuery { Month = january, PageSize = 1 }, default);
        MonthlyHistoryResponse unclassifiedHistory = await new LedgerReadService(context).GetPagedHistoryAsync(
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
        MonthlyInsightsResponse recategorized = await new LedgerReadService(context).GetMonthlyInsightsAsync(january, default);
        MonthlyHistoryResponse categoryHistory = await new LedgerReadService(context).GetPagedHistoryAsync(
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

        MonthlyInsightsResponse current = await new LedgerReadService(context).GetMonthlyInsightsAsync(month, default);
        MonthlyInsightsResponse empty = await new LedgerReadService(context).GetMonthlyInsightsAsync(month.AddMonths(1), default);

        Assert.Equal("1.25", current.UncategorizedExpenseDecimal);
        Assert.Null(current.Comparison);
        Assert.Equal("0.00", empty.IncomeDecimal);
        Assert.Equal("0.00", empty.ExpenseDecimal);
        Assert.Equal("0.00", empty.NetMovementDecimal);
        Assert.Equal("0.00", empty.UncategorizedExpenseDecimal);
        Assert.Empty(empty.Categories);
        Assert.Null(empty.Comparison);
        Assert.Null((await new LedgerReadService(context).GetMonthlyInsightsAsync(DateOnly.MinValue, default)).Comparison);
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

        MonthlyInsightsResponse insights = await new LedgerReadService(context).GetMonthlyInsightsAsync(month, default);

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
