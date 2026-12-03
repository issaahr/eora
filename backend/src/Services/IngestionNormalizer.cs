using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Rules;
using HouseholdExpenseManager.Api.Services.Interfaces;

namespace HouseholdExpenseManager.Api.Services;

/// <inheritdoc />
public sealed class IngestionNormalizer(
    IValidator<IngestionMovementInput> validator,
    IIngestionReferenceStore references) : IIngestionNormalizer
{
    /// <inheritdoc />
    public async Task<IngestionNormalizationResult> NormalizeAsync(
        IngestionMovementInput input, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(input, cancellationToken);
        if (!validation.IsValid)
        {
            return new(IngestionNormalizationStatus.Invalid, null,
                validation.Errors.Select(error => new IngestionIssue(
                    error.PropertyName, Enum.Parse<IngestionIssueCode>(error.ErrorCode))).ToArray());
        }

        var binding = await references.ResolveAccountAsync(input.SourceRef, input.ExternalAccountRef, cancellationToken);
        if (binding is null && !await references.SourceExistsAsync(input.SourceRef, cancellationToken))
        {
            return new(IngestionNormalizationStatus.Invalid, null,
                [new(nameof(input.SourceRef), IngestionIssueCode.SourceUnavailable)]);
        }

        IngestionMovementInput movement = input with
        {
            Description = input.Description.Trim(),
            Amount = decimal.Round(input.Amount, Transaction.AmountScale),
            Currency = input.Currency.ToUpperInvariant(),
            SuggestedCategory = string.IsNullOrWhiteSpace(input.SuggestedCategory) ? null : input.SuggestedCategory.Trim(),
            Card = input.Card is { BillingStatus: IngestionBillingStatus.Confirmed } confirmed
                ? confirmed with { ForecastBillingMonth = null, ForecastEvidence = null, ForecastRuleVersion = null }
                : input.Card
        };

        var issues = GetReviewIssues(movement, binding);
        var referenceStatus = IngestionReferenceStatus.Unbound;
        if (binding is not null)
        {
            bool isNew = await references.RegisterMovementReferenceAsync(
                input.SourceRef, input.ExternalAccountRef, input.ExternalMovementRef, cancellationToken);
            referenceStatus = isNew ? IngestionReferenceStatus.New : IngestionReferenceStatus.Existing;
        }
        DateOnly? referenceDate = movement.Card is { } card ? card.BillingDueDate : movement.MovementDate;
        DateOnly? consolidationMonth = issues.Count == 0 && referenceDate is { } date
            ? new DateOnly(date.Year, date.Month, IngestionMovementRules.MonthStartDay)
            : null;
        var candidate = new IngestionReconciliationCandidate(movement, binding?.AccountId, consolidationMonth, referenceStatus);

        return new(issues.Count == 0 ? IngestionNormalizationStatus.Ready : IngestionNormalizationStatus.NeedsReview,
            candidate, issues);
    }

    private static List<IngestionIssue> GetReviewIssues(IngestionMovementInput movement, IngestionAccountBinding? binding)
    {
        List<IngestionIssue> issues = [];
        if (binding is null)
        {
            issues.Add(new(nameof(movement.ExternalAccountRef), IngestionIssueCode.UnlinkedAccount));
        }
        else if (binding.Kind == IngestionAccountKind.Unclassified)
        {
            issues.Add(new(nameof(movement.ExternalAccountRef), IngestionIssueCode.UnclassifiedAccount));
        }
        else if (binding.Kind == IngestionAccountKind.CreditCard && movement.Card is null &&
                 movement.OperationHint is not (IngestionOperationHint.CardBillPayment or IngestionOperationHint.CardAdjustment or IngestionOperationHint.CardCashback or IngestionOperationHint.CardReversal))
        {
            issues.Add(new(nameof(movement.Card), IngestionIssueCode.MissingCardDetails));
        }
        else if (binding.Kind == IngestionAccountKind.BankAccount &&
                 movement.OperationHint is IngestionOperationHint.CardCharge or IngestionOperationHint.CardAdjustment or IngestionOperationHint.CardCashback or IngestionOperationHint.CardReversal)
        {
            issues.Add(new(nameof(movement.OperationHint), IngestionIssueCode.AccountKindMismatch));
        }
        else if (movement.OperationHint == IngestionOperationHint.CardBillPayment &&
            (movement.Direction == IngestionDirection.Credit) != (binding.Kind == IngestionAccountKind.CreditCard))
        {
            issues.Add(new(nameof(movement.OperationHint), IngestionIssueCode.AccountKindMismatch));
        }
        if (movement.Currency != IngestionMovementRules.LedgerCurrency)
        {
            issues.Add(new(nameof(movement.Currency), IngestionIssueCode.LedgerCurrencyUnavailable));
        }
        if (movement.Card is { BillingStatus: IngestionBillingStatus.Unknown })
        {
            issues.Add(new(nameof(movement.Card), IngestionIssueCode.UnknownBillingMonth));
        }
        if (movement.OperationHint == IngestionOperationHint.CardBillPayment)
        {
            issues.Add(new(nameof(movement.OperationHint), IngestionIssueCode.BillPaymentNeedsReconciliation));
        }
        if (movement.ReviewedOperation != CardOperationDecision.CreditCashback &&
            movement.OperationHint is IngestionOperationHint.CardAdjustment or IngestionOperationHint.CardCashback or IngestionOperationHint.CardReversal)
        {
            issues.Add(new(nameof(movement.OperationHint), IngestionIssueCode.CardAdjustmentNeedsReconciliation));
        }
        return issues;
    }
}
