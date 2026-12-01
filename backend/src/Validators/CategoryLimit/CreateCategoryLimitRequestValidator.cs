using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.CategoryLimit.Request;

namespace HouseholdExpenseManager.Api.Validators.CategoryLimit;

public sealed class CreateCategoryLimitRequestValidator : AbstractValidator<CreateCategoryLimitRequest>
{
    public CreateCategoryLimitRequestValidator()
    {
        RuleFor(request => request.CategoryId)
            .GreaterThan(0)
            .WithMessage("Selecione uma categoria válida.");

        RuleFor(request => request.Amount)
            .GreaterThan(0)
            .WithMessage("O limite deve ser positivo.")
            .PrecisionScale(Entities.CategoryLimit.AmountPrecision, Entities.CategoryLimit.AmountScale, ignoreTrailingZeros: true)
            .WithMessage("Informe um limite com até duas casas decimais dentro do valor permitido.");
    }
}
