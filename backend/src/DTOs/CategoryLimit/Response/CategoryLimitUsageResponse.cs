namespace HouseholdExpenseManager.Api.DTOs.CategoryLimit.Response;

public sealed record CategoryLimitUsageResponse(DateOnly Month, IReadOnlyList<CategoryLimitUsageItemResponse> Items);

public sealed record CategoryLimitUsageItemResponse(
    int CategoryId,
    string CategoryName,
    string AmountDecimal,
    string SpentDecimal,
    string RemainingDecimal,
    string ExceededDecimal,
    Guid Version);
