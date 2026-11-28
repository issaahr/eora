using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.DTOs.Account.Request;
using HouseholdExpenseManager.Api.DTOs.Account.Response;
using HouseholdExpenseManager.Api.DTOs.Transaction.Request;
using HouseholdExpenseManager.Api.DTOs.Transaction.Response;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Services;
using HouseholdExpenseManager.Api.Tests.Fixtures;
using Xunit;

namespace HouseholdExpenseManager.Api.Tests.Services;

public sealed class ManualExpenseHistoryTests
{
    [Fact]
    public async Task GetHistoryAsync_ShouldUseMovementDateAndExcludeLegacyTransactions()
    {
        await using AppDbContext context = TestDbContextFactory.Create();
        AccountService accounts = new(context);
        TransactionService transactions = new(context);
        AccountResponse account = await accounts.CreateAsync(new CreateAccountRequest("Carteira"), default);

        AccountTransactionResponse expense = await transactions.CreateManualExpenseAsync(
            new CreateManualExpenseRequest(account.Id, "Mercado", 89.50m, new DateOnly(2024, 2, 29)),
            default);
        await transactions.CreateManualExpenseAsync(
            new CreateManualExpenseRequest(account.Id, "Padaria", 12m, new DateOnly(2024, 3, 1)),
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
            await transactions.GetHistoryAsync(new DateOnly(2024, 2, 1), default));
        Assert.Equal(expense, item);
        Assert.Equal("Carteira", item.AccountName);
        Assert.Equal(89.50m, item.Amount);
    }
}
