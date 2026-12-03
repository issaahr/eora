using FluentValidation;
using Eora.Api.DTOs.Transaction.Request;

namespace Eora.Api.Validators.Transaction;

public sealed class ManualTransferRequestValidator : AbstractValidator<ManualTransferRequest>
{
    public ManualTransferRequestValidator()
    {
        Include(new ManualTransactionRequestValidator());

        RuleFor(request => request.DestinationAccountId)
            .GreaterThan(0)
            .WithMessage("Selecione uma conta de destino válida.");
    }
}
