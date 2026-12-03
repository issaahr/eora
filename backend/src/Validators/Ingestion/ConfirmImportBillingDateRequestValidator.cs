using FluentValidation;
using Eora.Api.DTOs.Ingestion;

namespace Eora.Api.Validators.Ingestion;

public sealed class ConfirmImportBillingDateRequestValidator : AbstractValidator<ConfirmImportBillingDateRequest>
{
    public ConfirmImportBillingDateRequestValidator() =>
        RuleFor(request => request.BillingDueDate).NotEmpty().WithMessage("Informe um vencimento válido.");
}
