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
        Account wallet = new() { Name = "Carteira" };
        Account savings = new() { Name = "Reserva" };
        DateOnly date = new(2026, 10, 31);

        context.Accounts.AddRange(wallet, savings);
        context.Transactions.Add(new Transaction
        {
            Account = wallet, Amount = 100m, Type = TransactionType.Income,
            TransactionDate = date, Description = "Receita de teste"
        });
        await context.SaveChangesAsync();
        TransactionService service = new(context);
        await service.CreateManualExpenseAsync(new ManualExpenseRequest(wallet.Id, "Mercado", 30m, date), default);
        AccountTransactionResponse transfer = await service.CreateManualTransferAsync(
            new ManualTransferRequest(wallet.Id, savings.Id, "Reserva", 50.01m, date), default);
        context.ChangeTracker.Clear();

        MonthlyHistoryResponse first = await service.GetPagedHistoryAsync(
            new HistoryQuery { Month = date, PageSize = 1 }, default);
        MonthlyHistoryResponse second = await service.GetPagedHistoryAsync(
            new HistoryQuery { Month = date, Page = 2, PageSize = 1 }, default);
        MonthlyHistoryResponse origin = await service.GetPagedHistoryAsync(
            new HistoryQuery { Month = date, AccountId = wallet.Id }, default);
        MonthlyHistoryResponse destination = await service.GetPagedHistoryAsync(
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
        MonthlyHistoryResponse afterDelete = await service.GetPagedHistoryAsync(
            new HistoryQuery { Month = date, AccountId = savings.Id, Page = 5 }, default);
        Assert.Equal(1, afterDelete.Page);
        Assert.Empty(afterDelete.Items);
        Assert.Equal("0.00", afterDelete.NetMovementDecimal);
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
