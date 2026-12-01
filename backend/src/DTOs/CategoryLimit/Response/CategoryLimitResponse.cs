namespace HouseholdExpenseManager.Api.DTOs.CategoryLimit.Response;

public sealed record CategoryLimitResponse(int CategoryId, string CategoryName, string AmountDecimal, Guid Version);
