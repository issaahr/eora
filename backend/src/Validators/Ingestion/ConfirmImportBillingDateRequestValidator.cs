using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.Ingestion;

namespace HouseholdExpenseManager.Api.Validators.Ingestion;

public sealed class ConfirmImportBillingDateRequestValidator : AbstractValidator<ConfirmImportBillingDateRequest>
{
    public ConfirmImportBillingDateRequestValidator() =>
        RuleFor(request => request.BillingDueDate).NotEmpty().WithMessage("Informe um vencimento válido.");
}
