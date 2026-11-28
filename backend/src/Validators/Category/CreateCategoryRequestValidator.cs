using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.Category.Request;

namespace HouseholdExpenseManager.Api.Validators.Category;

public sealed class CreateCategoryRequestValidator : AbstractValidator<CreateCategoryRequest>
{
    public CreateCategoryRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty()
            .WithMessage("O nome da categoria é obrigatório.")
            .MaximumLength(Entities.Category.NameMaxLength)
            .WithMessage("O nome da categoria deve ter no máximo {MaxLength} caracteres.");
    }
}
