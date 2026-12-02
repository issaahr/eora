using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.Transaction.Request;

namespace HouseholdExpenseManager.Api.Validators.Transaction;

public sealed class ManualTransactionRequestValidator
    : AbstractValidator<ManualTransactionRequest>
{
    public ManualTransactionRequestValidator()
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
            .PrecisionScale(Entities.Transaction.AmountPrecision, Entities.Transaction.AmountScale, ignoreTrailingZeros: true)
            .WithMessage("Informe um valor com até duas casas decimais dentro do limite permitido.");

        RuleFor(request => request.TransactionDate)
            .NotEmpty()
            .WithMessage("A data da movimentação é obrigatória.");

        RuleFor(request => request.BillingDueDate)
            .Must((request, dueDate) => dueDate is null || !request.ClearBillingDueDate && dueDate >= request.TransactionDate)
            .WithMessage("O vencimento deve ser igual ou posterior à data da compra.");
    }
}
