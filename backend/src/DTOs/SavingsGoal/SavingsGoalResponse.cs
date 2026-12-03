using Eora.Api.Enums;

namespace Eora.Api.DTOs.SavingsGoal;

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
