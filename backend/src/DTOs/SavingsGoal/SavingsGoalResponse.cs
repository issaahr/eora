using HouseholdExpenseManager.Api.Enums;

namespace HouseholdExpenseManager.Api.DTOs.SavingsGoal;

public sealed record SavingsGoalResponse(
    int Id,
    string Name,
    string TargetAmountDecimal,
    DateOnly TargetDate,
    string ReservedAmountDecimal,
    decimal ProgressPercent,
    string RemainingAmountDecimal,
    string? MonthlyAmountDecimal,
    SavingsGoalStatus Status,
    Guid Version);
