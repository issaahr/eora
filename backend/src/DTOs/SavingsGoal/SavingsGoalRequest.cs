using System.Text.Json.Serialization;

namespace Eora.Api.DTOs.SavingsGoal;

public sealed record SavingsGoalRequest(
    string Name,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] decimal TargetAmount,
    DateOnly TargetDate);
