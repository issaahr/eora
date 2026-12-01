using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.Transaction.Request;

namespace HouseholdExpenseManager.Api.Validators.Transaction;

/// <summary>
/// Valida as regras de entrada para criação de uma transação.
/// </summary>
public sealed class CreateTransactionRequestValidator
    : AbstractValidator<CreateTransactionRequest>
{
    public CreateTransactionRequestValidator()
    {
        RuleFor(x => x.Description)
            .Must(description => !string.IsNullOrWhiteSpace(description))
            .WithMessage("A descrição é obrigatória.")
            .MinimumLength(2)
            .WithMessage("A descrição deve possuir pelo menos 2 caracteres.")
            .MaximumLength(Entities.Transaction.DescriptionMaxLength)
            .WithMessage("A descrição deve possuir no máximo {MaxLength} caracteres.");

        RuleFor(x => x.Amount)
            .GreaterThan(0)
            .WithMessage("O valor da transação deve ser positivo.")
            .PrecisionScale(Entities.Transaction.AmountPrecision, Entities.Transaction.AmountScale, ignoreTrailingZeros: true)
            .WithMessage("Informe um valor com até duas casas decimais dentro do limite permitido.");

        RuleFor(x => x.Type)
            .Must(type => type is Enums.TransactionType.Expense or Enums.TransactionType.Income)
            .WithMessage("O tipo da transação é inválido.");

        RuleFor(x => x.PersonId)
            .GreaterThan(0)
            .WithMessage("O ID da pessoa deve ser um número positivo.");
    }
}
