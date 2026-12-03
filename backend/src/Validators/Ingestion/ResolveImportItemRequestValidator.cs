using FluentValidation;
using Eora.Api.DTOs.Ingestion;

namespace Eora.Api.Validators.Ingestion;

public sealed class ResolveImportItemRequestValidator : AbstractValidator<ResolveImportItemRequest>
{
    public ResolveImportItemRequestValidator()
    {
        RuleFor(request => request.Decision).IsInEnum().WithMessage("Informe uma decisão válida.");
        RuleFor(request => request.TransactionId)
            .Must((request, id) => request.Decision == ImportReviewDecision.MatchExisting ? id is > 0 : id is null)
            .WithMessage("Informe um lançamento apenas ao confirmar uma correspondência.");
    }
}
