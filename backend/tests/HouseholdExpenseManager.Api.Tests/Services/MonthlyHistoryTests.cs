using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.DTOs.Transaction.Request;
using HouseholdExpenseManager.Api.DTOs.Transaction.Response;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Services;
using HouseholdExpenseManager.Api.Tests.Fixtures;
using Xunit;

namespace HouseholdExpenseManager.Api.Tests.Services;

public sealed class MonthlyHistoryTests
{
    [Fact]
    public async Task History_ShouldPageFilteredRowsAndCountTransfersOnlyInAccountMovement()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        Account wallet = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Carteira" };
        Account savings = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Reserva" };
        DateOnly date = new(2026, 10, 31);

        context.Accounts.AddRange(wallet, savings);
        context.Transactions.Add(new Transaction
        {
            WorkspaceId = context.WorkspaceId, Account = wallet, Amount = 100m, Type = TransactionType.Income,
            TransactionDate = date, Description = "Receita de teste"
        });
        await context.SaveChangesAsync();
        TransactionService service = new(context);
        await service.CreateManualExpenseAsync(new ManualTransactionRequest(wallet.Id, "Mercado", 30m, date), default);
        AccountTransactionResponse transfer = await service.CreateManualTransferAsync(
            new ManualTransferRequest(wallet.Id, savings.Id, "Reserva", 50.01m, date), default);
        context.ChangeTracker.Clear();

        MonthlyHistoryResponse first = await new LedgerReadService(context).GetPagedHistoryAsync(
            new HistoryQuery { Month = date, PageSize = 1 }, default);
        MonthlyHistoryResponse second = await new LedgerReadService(context).GetPagedHistoryAsync(
            new HistoryQuery { Month = date, Page = 2, PageSize = 1 }, default);
        MonthlyHistoryResponse origin = await new LedgerReadService(context).GetPagedHistoryAsync(
            new HistoryQuery { Month = date, AccountId = wallet.Id }, default);
        MonthlyHistoryResponse destination = await new LedgerReadService(context).GetPagedHistoryAsync(
            new HistoryQuery { Month = date, AccountId = savings.Id }, default);

        Assert.Equal(3, first.TotalCount);
        Assert.Equal("100.00", first.IncomeDecimal);
        Assert.Equal("30.00", first.ExpenseDecimal);
        Assert.Equal("70.00", first.NetMovementDecimal);
        Assert.Equal(transfer, Assert.Single(first.Items));
        Assert.Equal("Mercado", Assert.Single(second.Items).Description);
        Assert.Equal("30.00", second.ExpenseDecimal);
        Assert.Equal("19.99", origin.NetMovementDecimal);
        Assert.Equal("0.00", destination.ExpenseDecimal);
        Assert.Equal("0.00", destination.IncomeDecimal);
        Assert.Equal("50.01", destination.NetMovementDecimal);
        Assert.Equal(transfer, Assert.Single(destination.Items));

        await service.DeleteManualTransferAsync(transfer.Id, default);
        MonthlyHistoryResponse afterDelete = await new LedgerReadService(context).GetPagedHistoryAsync(
            new HistoryQuery { Month = date, AccountId = savings.Id, Page = 5 }, default);
        Assert.Equal(1, afterDelete.Page);
        Assert.Empty(afterDelete.Items);
        Assert.Equal("0.00", afterDelete.NetMovementDecimal);
    }

    [Fact]
    public async Task History_ShouldApplyAllFiltersBeforeCountingAndPaging()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        Account wallet = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Carteira" };
        Account savings = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Reserva" };
        Category food = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Alimentação", NormalizedName = "ALIMENTAÇÃO" };
        Category travel = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Transporte", NormalizedName = "TRANSPORTE" };
        DateOnly october = new(2026, 10, 1);
        DateOnly date = october.AddDays(14);
        Transaction first = new()
        {
            WorkspaceId = context.WorkspaceId, Account = wallet, Category = food, Amount = 20.01m, Type = TransactionType.Expense,
            TransactionDate = date, Description = "Despesa anterior", Origin = TransactionOrigin.Manual
        };
        Transaction second = new()
        {
            WorkspaceId = context.WorkspaceId, Account = wallet, Category = food, Amount = 35.52m, Type = TransactionType.Expense,
            TransactionDate = date, Description = "Despesa mais recente"
        };
        context.Transactions.AddRange(first, second,
            new Transaction
            {
                WorkspaceId = context.WorkspaceId, Account = wallet, Category = food, Amount = 100m, Type = TransactionType.Income,
                TransactionDate = date, Description = "Outro tipo"
            },
            new Transaction
            {
                WorkspaceId = context.WorkspaceId, Account = wallet, Category = travel, Amount = 200m, Type = TransactionType.Expense,
                TransactionDate = date, Description = "Outra categoria"
            },
            new Transaction
            {
                WorkspaceId = context.WorkspaceId, Account = savings, Category = food, Amount = 300m, Type = TransactionType.Expense,
                TransactionDate = date, Description = "Outra conta"
            },
            new Transaction
            {
                WorkspaceId = context.WorkspaceId, Account = wallet, Category = food, Amount = 400m, Type = TransactionType.Expense,
                TransactionDate = october.AddDays(-1), Description = "Outro mês"
            });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        MonthlyHistoryResponse history = await new LedgerReadService(context).GetPagedHistoryAsync(new HistoryQuery
        {
            Month = october, AccountId = wallet.Id, Type = TransactionType.Expense,
            CategoryId = food.Id, Page = 2, PageSize = 1
        }, default);

        Assert.Equal(2, history.Page);
        Assert.Equal(2, history.TotalCount);
        Assert.Equal(first.Id, Assert.Single(history.Items).Id);
        Assert.Equal("0.00", history.IncomeDecimal);
        Assert.Equal("55.53", history.ExpenseDecimal);
        Assert.Equal("-55.53", history.NetMovementDecimal);
    }

    [Fact]
    public async Task History_ShouldIncludeBothKindsOfEntriesWithoutCategory()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        Account wallet = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Carteira" };
        Category food = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Alimentação", NormalizedName = "ALIMENTAÇÃO" };
        DateOnly month = new(2026, 10, 1);
        context.Transactions.AddRange(
            new Transaction
            {
                WorkspaceId = context.WorkspaceId, Account = wallet, Amount = 20.01m, Type = TransactionType.Expense,
                TransactionDate = month, Description = "Sem classificação inicial"
            },
            new Transaction
            {
                WorkspaceId = context.WorkspaceId, Account = wallet, Amount = 8.20m, Type = TransactionType.Expense,
                TransactionDate = month, Description = "Categoria removida", CategoryManuallySet = true
            },
            new Transaction
            {
                WorkspaceId = context.WorkspaceId, Account = wallet, Category = food, Amount = 30m, Type = TransactionType.Expense,
                TransactionDate = month, Description = "Com categoria"
            });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        MonthlyHistoryResponse history = await new LedgerReadService(context).GetPagedHistoryAsync(new HistoryQuery
        {
            Month = month, AccountId = wallet.Id, Type = TransactionType.Expense, Uncategorized = true
        }, default);

        Assert.Equal(2, history.TotalCount);
        Assert.All(history.Items, item => Assert.Null(item.CategoryId));
        Assert.Contains(history.Items, item => item.CategoryManuallySet);
        Assert.Contains(history.Items, item => !item.CategoryManuallySet);
        Assert.Equal("28.21", history.ExpenseDecimal);
        Assert.Equal("-28.21", history.NetMovementDecimal);
    }

    [Fact]
    public async Task ManualIncome_ShouldUpdateMonthlyTotalsWhenCreatedMovedAndDeleted()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        Account wallet = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Carteira" };
        Account savings = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Reserva" };
        context.Accounts.AddRange(wallet, savings);
        await context.SaveChangesAsync();
        TransactionService service = new(context);

        DateOnly october = new(2026, 10, 1);
        DateOnly november = october.AddMonths(1);
        ManualTransactionRequest request = new(wallet.Id, "Receita de teste", 70368744177664.01m, october.AddDays(30));
        AccountTransactionResponse expense = await service.CreateManualExpenseAsync(
            new ManualTransactionRequest(wallet.Id, "Mercado", 30.05m, october), default);
        AccountTransactionResponse income = await service.CreateManualIncomeAsync(request, default);
        context.ChangeTracker.Clear();

        MonthlyHistoryResponse history = await new LedgerReadService(context).GetPagedHistoryAsync(
            new HistoryQuery { Month = october, AccountId = wallet.Id, PageSize = 1 }, default);
        Assert.True(income.IsManualIncome);
        Assert.Equal(income, Assert.Single(history.Items));
        Assert.Equal("70368744177664.01", history.IncomeDecimal);
        Assert.Equal("30.05", history.ExpenseDecimal);
        Assert.Equal("70368744177633.96", history.NetMovementDecimal);
        await Assert.ThrowsAsync<NotFoundException>(() => service.DeleteManualIncomeAsync(expense.Id, default));

        AccountTransactionResponse updated = await service.UpdateManualIncomeAsync(
            income.Id, request with { AccountId = savings.Id, Amount = 200.10m, TransactionDate = november }, default);
        context.ChangeTracker.Clear();

        history = await new LedgerReadService(context).GetPagedHistoryAsync(new HistoryQuery { Month = october }, default);
        Assert.Equal(expense, Assert.Single(history.Items));
        Assert.Equal("0.00", history.IncomeDecimal);
        Assert.Equal("-30.05", history.NetMovementDecimal);

        HistoryQuery savingsInNovember = new() { Month = november, AccountId = savings.Id };
        history = await new LedgerReadService(context).GetPagedHistoryAsync(savingsInNovember, default);
        Assert.Equal(income.Id, updated.Id);
        Assert.Equal(updated, Assert.Single(history.Items));
        Assert.Equal("200.10", history.IncomeDecimal);
        Assert.Equal("200.10", history.NetMovementDecimal);

        await service.DeleteManualIncomeAsync(income.Id, default);

        history = await new LedgerReadService(context).GetPagedHistoryAsync(savingsInNovember, default);
        Assert.Empty(history.Items);
        Assert.Equal("0.00", history.IncomeDecimal);
        Assert.Equal("0.00", history.NetMovementDecimal);
    }

    [Fact]
    public async Task CreateTransfer_ShouldRejectSameAccountAsOriginAndDestination()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        TransactionService service = new(context);
        await Assert.ThrowsAsync<BusinessException>(() => service.CreateManualTransferAsync(
            new ManualTransferRequest(1, 1, "Transferência inválida", 10m, new DateOnly(2026, 10, 1)), default));
    }
}
