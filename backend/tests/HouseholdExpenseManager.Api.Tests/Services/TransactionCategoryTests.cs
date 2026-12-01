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

public sealed class TransactionCategoryTests
{
    [Fact]
    public async Task ManualEntry_ShouldKeepManualDecisionAfterChangingAndClearingItsCategory()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        Account account = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Carteira de teste" };
        Category food = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Alimentação", NormalizedName = "ALIMENTAÇÃO" };
        Category market = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Mercado", NormalizedName = "MERCADO" };
        context.AddRange(account, food, market);
        await context.SaveChangesAsync();
        TransactionService service = new(context);

        DateOnly date = new(2026, 11, 1);
        ManualTransactionRequest request = new(account.Id, "Compra de teste", 89.51m, date);
        AccountTransactionResponse created = await service.CreateManualExpenseAsync(request, default);
        Assert.Null(created.CategoryId);
        Assert.False(created.CategoryManuallySet);

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.SetCategoryAsync(created.Id, new(food.Id), default, created.Version + 1));
        TransactionCategoryResponse assigned = await service.SetCategoryAsync(created.Id, new(food.Id), default, created.Version);
        Assert.Equal(new TransactionCategoryResponse(created.Id, food.Id, food.Name, true, created.Version), assigned);
        context.ChangeTracker.Clear();

        AccountTransactionResponse updated = await service.UpdateManualExpenseAsync(
            created.Id, request with { Description = "Descrição corrigida" }, default);
        Assert.Equal(food.Id, updated.CategoryId);
        Assert.Equal(food.Name, updated.CategoryName);
        Assert.True(updated.CategoryManuallySet);

        await service.SetCategoryAsync(created.Id, new(market.Id), default);
        context.ChangeTracker.Clear();
        MonthlyHistoryResponse history = await new LedgerReadService(context).GetPagedHistoryAsync(new HistoryQuery { Month = date }, default);
        Assert.Equal(market.Id, Assert.Single(history.Items).CategoryId);
        Assert.Equal("89.51", history.ExpenseDecimal);

        TransactionCategoryResponse cleared = await service.SetCategoryAsync(created.Id, new(null), default);
        Assert.Equal(new TransactionCategoryResponse(created.Id, null, null, true, created.Version), cleared);
        context.ChangeTracker.Clear();
        Assert.Equal(cleared, await service.SetCategoryAsync(created.Id, new(null), default));

        AccountTransactionResponse item = Assert.Single(await new LedgerReadService(context).GetHistoryAsync(date, default));
        Assert.Null(item.CategoryId);
        Assert.Null(item.CategoryName);
        Assert.True(item.CategoryManuallySet);
        Assert.Equal("Descrição corrigida", item.Description);
        Assert.Equal("89.51", item.AmountDecimal);
    }

    [Fact]
    public async Task SetCategoryAsync_ShouldClassifyAnAccountEntryWithoutManualOrigin()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        Category category = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Transporte", NormalizedName = "TRANSPORTE" };
        DateOnly date = new(2026, 11, 7);
        Transaction transaction = new()
        {
            WorkspaceId = context.WorkspaceId,
            Account = new Account { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Conta de teste" },
            Description = "Movimento externo de teste",
            Amount = 20.01m,
            Type = TransactionType.Expense,
            TransactionDate = date
        };
        context.AddRange(category, transaction);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        TransactionService service = new(context);

        await service.SetCategoryAsync(transaction.Id, new(category.Id), default);

        AccountTransactionResponse item = Assert.Single(await new LedgerReadService(context).GetHistoryAsync(date, default));
        Assert.True(item.CategoryManuallySet);
        Assert.Equal(category.Id, item.CategoryId);
        Assert.False(item.IsManualExpense);
        Assert.Equal("20.01", item.AmountDecimal);
    }

    [Fact]
    public async Task SetCategoryAsync_ShouldRejectMissingCategoriesAndEntriesOutsideTheLedger()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        Account account = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Carteira de teste" };
        Transaction legacy = new()
        {
            Person = new Person { Name = "Pessoa de teste", BirthDate = new DateOnly(1990, 1, 1) },
            Description = "Lançamento de teste antigo",
            Amount = 10m,
            Type = TransactionType.Expense
        };
        context.AddRange(account, legacy);
        await context.SaveChangesAsync();
        TransactionService service = new(context);
        DateOnly date = new(2026, 11, 1);
        AccountTransactionResponse expense = await service.CreateManualExpenseAsync(
            new ManualTransactionRequest(account.Id, "Gasto de teste", 5m, date), default);

        await Assert.ThrowsAsync<NotFoundException>(() => service.SetCategoryAsync(expense.Id, new(999), default));
        await Assert.ThrowsAsync<NotFoundException>(() => service.SetCategoryAsync(legacy.Id, new(null), default));

        AccountTransactionResponse item = Assert.Single(await new LedgerReadService(context).GetHistoryAsync(date, default));
        Assert.Null(item.CategoryId);
        Assert.False(item.CategoryManuallySet);
    }
}
