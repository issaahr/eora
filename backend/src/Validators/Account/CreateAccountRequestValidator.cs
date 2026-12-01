using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.Account.Request;

namespace HouseholdExpenseManager.Api.Validators.Account;

public sealed class CreateAccountRequestValidator : AbstractValidator<CreateAccountRequest>
{
    public CreateAccountRequestValidator()
    {
        RuleFor(request => request.Kind).IsInEnum().WithMessage("Informe um tipo de conta válido.");
        RuleFor(request => request.Name)
            .NotEmpty()
            .WithMessage("O nome da conta é obrigatório.")
            .MaximumLength(Entities.Account.NameMaxLength)
            .WithMessage("O nome da conta deve ter no máximo {MaxLength} caracteres.");
    }
}
