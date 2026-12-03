using System.Text.Json.Serialization;

namespace Eora.Api.DTOs.SavingsGoal;

public sealed record SavingsContributionRequest(
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] decimal Amount,
    int? TransferId);
