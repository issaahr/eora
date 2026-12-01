using System.Text.Json.Serialization;

namespace HouseholdExpenseManager.Api.DTOs.SavingsGoal;

public sealed record SavingsContributionRequest(
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] decimal Amount,
    int? TransferId);
