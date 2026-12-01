using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.CategoryLimit.Request;

namespace HouseholdExpenseManager.Api.Validators.CategoryLimit;

public sealed class CategoryLimitUsageQueryValidator : AbstractValidator<CategoryLimitUsageQuery>
{
    public CategoryLimitUsageQueryValidator()
    {
        RuleFor(query => query.Month)
            .Must(month => month.Day == 1)
            .WithMessage("Informe o primeiro dia do mês.");
    }
}
