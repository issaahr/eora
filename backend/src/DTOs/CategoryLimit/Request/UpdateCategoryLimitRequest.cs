using System.Text.Json.Serialization;

namespace HouseholdExpenseManager.Api.DTOs.CategoryLimit.Request;

public sealed record UpdateCategoryLimitRequest(
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] decimal Amount);
