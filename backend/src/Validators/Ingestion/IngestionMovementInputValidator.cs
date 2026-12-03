using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Rules;

namespace HouseholdExpenseManager.Api.Validators.Ingestion;

public sealed class IngestionMovementInputValidator : AbstractValidator<IngestionMovementInput>
{
    private const int MaxBillChargeReferences = 500;

    public IngestionMovementInputValidator()
    {
        RuleFor(item => item.SourceRef).NotEmpty()
            .WithErrorCode(nameof(IngestionIssueCode.InvalidSourceReference));
        RuleFor(item => item.ExternalAccountRef).Must(IngestionReferenceRules.IsValid)
            .WithErrorCode(nameof(IngestionIssueCode.InvalidExternalReference));
        RuleFor(item => item.ExternalMovementRef).Must(IngestionReferenceRules.IsValid)
            .WithErrorCode(nameof(IngestionIssueCode.InvalidExternalReference));
        RuleFor(item => item.MovementDate).NotEmpty()
            .WithErrorCode(nameof(IngestionIssueCode.InvalidMovementDate));
        RuleFor(item => item.Description).Must(description =>
                !string.IsNullOrWhiteSpace(description) &&
                description.Trim().Length <= Entities.Transaction.DescriptionMaxLength && !description.Contains('\0'))
            .WithErrorCode(nameof(IngestionIssueCode.InvalidDescription));
        RuleFor(item => item.Direction).IsInEnum()
            .WithErrorCode(nameof(IngestionIssueCode.InvalidDirection));
        RuleFor(item => item.Amount).Cascade(CascadeMode.Stop)
            .GreaterThan(0).WithErrorCode(nameof(IngestionIssueCode.InvalidAmount))
            .PrecisionScale(Entities.Transaction.AmountPrecision, Entities.Transaction.AmountScale, ignoreTrailingZeros: true)
            .WithErrorCode(nameof(IngestionIssueCode.InvalidAmount));
        RuleFor(item => item.Currency).Must(currency =>
                currency is { Length: IngestionMovementRules.CurrencyCodeLength } && currency.All(char.IsAsciiLetter))
            .WithErrorCode(nameof(IngestionIssueCode.InvalidCurrency));
        RuleFor(item => item.SettlementStatus).IsInEnum()
            .WithErrorCode(nameof(IngestionIssueCode.InvalidSettlementStatus));
        RuleFor(item => item.SuggestedCategory).Must(suggestion => suggestion is null ||
                (suggestion.Trim().Length <= Entities.Category.NameMaxLength && !suggestion.Contains('\0')))
            .WithErrorCode(nameof(IngestionIssueCode.InvalidSuggestedCategory));
        RuleFor(item => item.OperationHint).IsInEnum()
            .WithErrorCode(nameof(IngestionIssueCode.InvalidOperationHint));
        RuleFor(item => item.Card).Must((item, card) =>
                item.OperationHint == IngestionOperationHint.CardCharge
                    ? item.Direction == IngestionDirection.Debit
                    : card is null)
            .WithErrorCode(nameof(IngestionIssueCode.InvalidCardDetails));
        RuleFor(item => item.Card).Must(HasValidBillingDates)
            .WithErrorCode(nameof(IngestionIssueCode.InvalidBillingDetails));
        RuleFor(item => item.Card).Must(card =>
                card is null or { ForecastEvidence: null, ForecastRuleVersion: null } ||
                card is { BillingStatus: IngestionBillingStatus.Forecast, ForecastEvidence: { } evidence,
                    ForecastRuleVersion: > 0 } && Enum.IsDefined(evidence))
            .WithErrorCode(nameof(IngestionIssueCode.InvalidBillingDetails));
        RuleFor(item => item.Card).Must(card => card is null ||
                (card.InstallmentNumber is not <= 0 && card.TotalInstallments is not <= 0 &&
                 !(card.InstallmentNumber > card.TotalInstallments)))
            .WithErrorCode(nameof(IngestionIssueCode.InvalidInstallments));
        RuleFor(item => item.BillPayment).Must((item, payment) => payment is null ||
            (item.OperationHint == IngestionOperationHint.CardBillPayment && item.Direction == IngestionDirection.Credit &&
             IngestionReferenceRules.IsValid(payment.PayerExternalAccountRef) &&
             (payment.PayerDebit is null || (IngestionReferenceRules.IsValid(payment.PayerDebit.ExternalMovementRef) &&
                                            payment.PayerDebit.MovementDate != DateOnly.MinValue)) &&
             payment.BillingDueDate != DateOnly.MinValue &&
             payment.ChargeReferences is { Count: > 0 and <= MaxBillChargeReferences } references &&
             references.All(IngestionReferenceRules.IsValid) &&
             references.Distinct(StringComparer.Ordinal).Count() == references.Count))
            .WithErrorCode(nameof(IngestionIssueCode.InvalidBillPaymentEvidence));
    }

    private static bool HasValidBillingDates(IngestionCardInput? card) =>
        card is null || (card.PurchaseDate != DateOnly.MinValue && (card.BillingStatus switch
        {
            IngestionBillingStatus.Confirmed => card.BillingDueDate is { } due && due != DateOnly.MinValue &&
                (card.PurchaseDate is not { } purchase || due >= purchase),
            IngestionBillingStatus.Forecast => card.BillingDueDate is null &&
                card.ForecastBillingMonth is { Day: IngestionMovementRules.MonthStartDay } month && month != DateOnly.MinValue,
            IngestionBillingStatus.Unknown => card.BillingDueDate is null && card.ForecastBillingMonth is null,
            _ => false
        }));
}
