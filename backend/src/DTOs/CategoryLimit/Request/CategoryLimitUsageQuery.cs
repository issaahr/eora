using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace HouseholdExpenseManager.Api.DTOs.CategoryLimit.Request;

public sealed class CategoryLimitUsageQuery
{
    [BindRequired]
    public DateOnly Month { get; init; }
}
