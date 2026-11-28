using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.Transaction.Request;

namespace HouseholdExpenseManager.Api.Validators.Transaction;

public sealed class CreateManualExpenseRequestValidator
    : AbstractValidator<CreateManualExpenseRequest>
{
    public CreateManualExpenseRequestValidator()
    {
        RuleFor(request => request.AccountId)
            .GreaterThan(0)
            .WithMessage("Selecione uma conta válida.");

        RuleFor(request => request.Description)
            .NotEmpty()
            .WithMessage("A descrição é obrigatória.")
            .MaximumLength(Entities.Transaction.DescriptionMaxLength)
            .WithMessage("A descrição deve ter no máximo {MaxLength} caracteres.");

        RuleFor(request => request.Amount)
            .GreaterThan(0)
            .WithMessage("O valor deve ser positivo.")
            .PrecisionScale(18, 2, ignoreTrailingZeros: true)
            .WithMessage("Informe um valor com até duas casas decimais dentro do limite permitido.");

        RuleFor(request => request.TransactionDate)
            .NotEmpty()
            .WithMessage("A data da movimentação é obrigatória.");
    }
}
