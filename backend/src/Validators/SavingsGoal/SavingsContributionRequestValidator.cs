using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.SavingsGoal;

namespace HouseholdExpenseManager.Api.Validators.SavingsGoal;

public sealed class SavingsContributionRequestValidator : AbstractValidator<SavingsContributionRequest>
{
    public SavingsContributionRequestValidator()
    {
        RuleFor(request => request.Amount).GreaterThan(0)
            .PrecisionScale(Entities.Transaction.AmountPrecision, Entities.Transaction.AmountScale, ignoreTrailingZeros: true);
        RuleFor(request => request.TransferId).GreaterThan(0);
    }
}
