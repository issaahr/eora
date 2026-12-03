using FluentValidation;
using Eora.Api.DTOs.CategoryLimit.Request;

namespace Eora.Api.Validators.CategoryLimit;

public sealed class CategoryLimitUsageQueryValidator : AbstractValidator<CategoryLimitUsageQuery>
{
    public CategoryLimitUsageQueryValidator()
    {
        RuleFor(query => query.Month)
            .Must(month => month.Day == 1)
            .WithMessage("Informe o primeiro dia do mês.");
    }
}
