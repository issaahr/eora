using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.SavingsGoal;

namespace HouseholdExpenseManager.Api.Validators.SavingsGoal;

public sealed class SavingsGoalRequestValidator : AbstractValidator<SavingsGoalRequest>
{
    public SavingsGoalRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(Entities.SavingsGoal.NameMaxLength);
        RuleFor(request => request.TargetAmount).GreaterThan(0)
            .PrecisionScale(Entities.Transaction.AmountPrecision, Entities.Transaction.AmountScale, ignoreTrailingZeros: true);
        RuleFor(request => request.TargetDate).NotEmpty();
    }
}
