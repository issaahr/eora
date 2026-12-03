using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Rules;

namespace HouseholdExpenseManager.Api.Validators.Ingestion;

public sealed class ReviewCardMonthRequestValidator : AbstractValidator<ReviewCardMonthRequest>
{
    public ReviewCardMonthRequestValidator() => RuleFor(request => request.Month)
        .Must(IsMonth)
        .WithMessage("Informe o mês no formato AAAA-MM-01.");

    internal static bool IsMonth(DateOnly month) =>
        month != DateOnly.MinValue && month.Day == IngestionMovementRules.MonthStartDay;
}

public sealed class ReviewCardMonthBatchRequestValidator : AbstractValidator<ReviewCardMonthBatchRequest>
{
    public ReviewCardMonthBatchRequestValidator()
    {
        RuleFor(request => request.Month).Must(ReviewCardMonthRequestValidator.IsMonth)
            .WithMessage("Informe o mês no formato AAAA-MM-01.");
        RuleFor(request => request.Items).Must(items =>
                items is { Count: >= 2 and <= ImportBatchRules.MaxMovements } &&
                items.All(item => item is { Number: > 0 }) &&
                items.Select(item => item.Number).Distinct().Count() == items.Count)
            .WithMessage("Selecione ao menos duas cobranças distintas do mesmo lote.");
    }
}
