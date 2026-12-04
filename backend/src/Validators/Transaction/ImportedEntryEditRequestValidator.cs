using FluentValidation;
using Eora.Api.DTOs.Transaction.Request;

namespace Eora.Api.Validators.Transaction;

public sealed class ImportedEntryEditRequestValidator : AbstractValidator<ImportedEntryEditRequest>
{
    public ImportedEntryEditRequestValidator()
    {
        RuleFor(r => r.Description).NotEmpty().MaximumLength(Entities.Transaction.DescriptionMaxLength)
            .Must(value => value is null || !value.Contains('\0')).WithMessage("Informe uma descrição válida.");
        RuleFor(r => r.TransactionDate).NotEmpty();
        RuleFor(r => r.Amount).GreaterThan(0).PrecisionScale(Entities.Transaction.AmountPrecision,
            Entities.Transaction.AmountScale, ignoreTrailingZeros: true);
    }
}
