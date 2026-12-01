using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.DTOs.Account.Request;
using HouseholdExpenseManager.Api.DTOs.Account.Response;
using HouseholdExpenseManager.Api.DTOs.Transaction.Request;
using HouseholdExpenseManager.Api.DTOs.Transaction.Response;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Services;
using HouseholdExpenseManager.Api.Tests.Fixtures;
using Xunit;

namespace HouseholdExpenseManager.Api.Tests.Services;

public sealed class ManualExpenseHistoryTests
{
    [Fact]
    public async Task CreateManualExpense_ShouldReplayEquivalentRequestAndRejectDifferentPayload()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        AccountService accounts = new(context);
        TransactionService transactions = new(context);
        AccountResponse account = await accounts.CreateAsync(new CreateAccountRequest("Carteira"), default);
        ManualTransactionRequest request = new(account.Id, "Mercado fictício", 12.34m, new DateOnly(2026, 2, 1));
        Guid key = Guid.NewGuid();

        AccountTransactionResponse first = await transactions.CreateManualExpenseAsync(request, default, key);
        AccountTransactionResponse replay = await transactions.CreateManualExpenseAsync(
            request with { Description = "  Mercado fictício  ", Amount = 12.340m }, default, key);
        Assert.Equal(first.Id, replay.Id);
        await Assert.ThrowsAsync<ConflictException>(() =>
            transactions.CreateManualExpenseAsync(request with { Amount = 12.35m }, default, key));
        Assert.Single(context.Transactions);
    }

    [Fact]
    public async Task GetHistoryAsync_ShouldUseMovementDateAndExcludeLegacyTransactions()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        AccountService accounts = new(context);
        TransactionService transactions = new(context);
        AccountResponse account = await accounts.CreateAsync(new CreateAccountRequest("Carteira"), default);

        AccountTransactionResponse expense = await transactions.CreateManualExpenseAsync(
            new ManualTransactionRequest(account.Id, "Mercado", 89.50m, new DateOnly(2024, 2, 29)),
            default);
        await transactions.CreateManualExpenseAsync(
            new ManualTransactionRequest(account.Id, "Padaria", 12m, new DateOnly(2024, 3, 1)),
            default);

        context.Transactions.Add(new Transaction
        {
            Person = new Person { Name = "Pessoa de teste", BirthDate = new DateOnly(1990, 1, 1) },
            Description = "Despesa antiga",
            CreatedAt = new DateTimeOffset(2024, 2, 28, 12, 0, 0, TimeSpan.Zero),
            Amount = 50m,
            Type = TransactionType.Expense
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        AccountTransactionResponse item = Assert.Single(
            await new LedgerReadService(context).GetHistoryAsync(new DateOnly(2024, 2, 1), default));
        Assert.Equal(expense, item);
        Assert.Equal("Carteira", item.AccountName);
        Assert.Equal(89.50m, item.Amount);
    }

    [Fact]
    public async Task GetHistoryAsync_ShouldPageSameDayEntriesByDescendingId()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        AccountService accounts = new(context);
        TransactionService transactions = new(context);
        AccountResponse account = await accounts.CreateAsync(new CreateAccountRequest("Carteira fictícia"), default);
        DateOnly month = new(2026, 2, 1);
        ManualTransactionRequest request = new(account.Id, "Despesa fictícia", 5.50m, month);
        AccountTransactionResponse first = await transactions.CreateManualExpenseAsync(request, default);
        AccountTransactionResponse latest = await transactions.CreateManualExpenseAsync(request, default);

        var firstPage = await new LedgerReadService(context).GetHistoryAsync(month, default, new TransactionPageQuery { PageSize = 1 });
        var secondPage = await new LedgerReadService(context).GetHistoryAsync(month, default, new TransactionPageQuery { Page = 2, PageSize = 1 });

        Assert.Equal(latest.Id, Assert.Single(firstPage).Id);
        Assert.Equal(first.Id, Assert.Single(secondPage).Id);
    }

    [Fact]
    public async Task ManualExpenseChanges_ShouldMoveBetweenMonthsAndRemoveTheEntry()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        AccountService accounts = new(context);
        TransactionService transactions = new(context);
        AccountResponse wallet = await accounts.CreateAsync(new CreateAccountRequest("Carteira"), default);
        AccountResponse checking = await accounts.CreateAsync(new CreateAccountRequest("Conta corrente"), default);
        DateOnly januaryDate = new(2026, 1, 31);
        DateOnly februaryDate = new(2026, 2, 1);
        AccountTransactionResponse expense = await transactions.CreateManualExpenseAsync(
            new ManualTransactionRequest(wallet.Id, "Mercado", 89.50m, januaryDate), default);
        context.ChangeTracker.Clear();

        AccountTransactionResponse updated = await transactions.UpdateManualExpenseAsync(
            expense.Id, new ManualTransactionRequest(checking.Id, "Mercado atualizado", 95.25m, februaryDate), default);
        context.ChangeTracker.Clear();

        Assert.Equal(expense.Id, updated.Id);
        Assert.Equal(checking.Id, updated.AccountId);
        Assert.Equal("Mercado atualizado", updated.Description);
        Assert.Equal(95.25m, updated.Amount);
        Assert.Empty(await new LedgerReadService(context).GetHistoryAsync(januaryDate, default));
        Assert.Equal(updated, Assert.Single(await new LedgerReadService(context).GetHistoryAsync(februaryDate, default)));

        await transactions.DeleteManualExpenseAsync(updated.Id, default);

        Assert.Empty(await new LedgerReadService(context).GetHistoryAsync(februaryDate, default));
        await Assert.ThrowsAsync<NotFoundException>(() => transactions.DeleteManualExpenseAsync(updated.Id, default));
    }

    [Fact]
    public async Task ManualExpenseChanges_ShouldRejectEntriesWithoutManualOrigin()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        Account account = new() { WorkspaceId = TestDbContextFactory.WorkspaceId, Name = "Carteira" };
        DateOnly date = new(2026, 2, 1);
        Transaction transaction = new()
        {
            WorkspaceId = account.WorkspaceId,
            Account = account,
            TransactionDate = date,
            Description = "Entrada externa",
            Amount = 50m,
            Type = TransactionType.Expense
        };
        context.Transactions.Add(transaction);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        TransactionService service = new(context);

        await Assert.ThrowsAsync<NotFoundException>(() => service.UpdateManualExpenseAsync(
            transaction.Id, new ManualTransactionRequest(account.Id, "Outra descrição", 60m, date), default));
        await Assert.ThrowsAsync<NotFoundException>(() => service.DeleteManualExpenseAsync(transaction.Id, default));

        AccountTransactionResponse item = Assert.Single(await new LedgerReadService(context).GetHistoryAsync(date, default));
        Assert.False(item.IsManualExpense);
        Assert.Equal("Entrada externa", item.Description);
    }
}
