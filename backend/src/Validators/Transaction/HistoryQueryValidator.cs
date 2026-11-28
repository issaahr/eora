using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.Transaction.Request;

namespace HouseholdExpenseManager.Api.Validators.Transaction;

public sealed class HistoryQueryValidator : AbstractValidator<HistoryQuery>
{
    public HistoryQueryValidator()
    {
        RuleFor(query => query.CategoryId)
            .Null()
            .WithMessage("Informe uma categoria ou selecione lançamentos sem categoria.")
            .When(query => query.Uncategorized);
    }
}
