using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Services;
using HouseholdExpenseManager.Api.Tests.Fixtures;
using Xunit;

namespace HouseholdExpenseManager.Api.Tests.Services;

public sealed class SavingsGoalTests
{
    [Fact]
    public async Task MonthlyPlanCountsTheCurrentMonthInFortalezaAndRoundsUp()
    {
        await using var context = TestDbContextFactory.Create();
        var service = new SavingsGoalService(context, new FixedClock());
        var goal = await service.CreateAsync(new("Viagem", 1200.01m, new(2027, 1, 31)), Guid.NewGuid(), default);

        Assert.Equal("0.00", goal.ReservedAmountDecimal);
        Assert.Equal("1200.01", goal.RemainingAmountDecimal);
        Assert.Equal("400.01", goal.MonthlyAmountDecimal);
        Assert.Equal(SavingsGoalStatus.Active, goal.Status);

        var dueToday = await service.UpdateAsync(goal.Id, new("Viagem", 1200.01m, new(2026, 11, 30)), goal.Version, default);
        Assert.Equal("1200.01", dueToday.MonthlyAmountDecimal);

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.UpdateAsync(goal.Id, new("Viagem", 1200m, new(2026, 11, 29)), goal.Version, default));

        var overdue = await service.UpdateAsync(goal.Id, new("Viagem", 1200m, new(2026, 11, 29)), dueToday.Version, default);
        Assert.Equal(SavingsGoalStatus.Overdue, overdue.Status);
        Assert.Null(overdue.MonthlyAmountDecimal);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 1, 1, 0, 0, TimeSpan.Zero);
    }
}
