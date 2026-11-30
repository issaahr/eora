using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.CategoryLimit.Request;

namespace HouseholdExpenseManager.Api.Validators.CategoryLimit;

public sealed class UpdateCategoryLimitRequestValidator : AbstractValidator<UpdateCategoryLimitRequest>
{
    public UpdateCategoryLimitRequestValidator()
    {
        RuleFor(request => request.Amount)
            .GreaterThan(0)
            .WithMessage("O limite deve ser positivo.")
            .PrecisionScale(Entities.CategoryLimit.AmountPrecision, Entities.CategoryLimit.AmountScale, ignoreTrailingZeros: true)
            .WithMessage("Informe um limite com até duas casas decimais dentro do valor permitido.");
    }
}
