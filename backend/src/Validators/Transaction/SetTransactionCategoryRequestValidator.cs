using FluentValidation;
using Eora.Api.DTOs.Transaction.Request;

namespace Eora.Api.Validators.Transaction;

public sealed class SetTransactionCategoryRequestValidator : AbstractValidator<SetTransactionCategoryRequest>
{
    public SetTransactionCategoryRequestValidator()
    {
        RuleFor(request => request.CategoryId)
            .Must(categoryId => categoryId is null or > 0)
            .WithMessage("Informe uma categoria válida ou nulo para limpar a categoria.");
    }
}
