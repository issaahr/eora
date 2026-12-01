using FluentValidation;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Entities;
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

        int? accountId = await references.ResolveAccountAsync(input.SourceRef, input.ExternalAccountRef, cancellationToken);
        if (accountId is null && !await references.SourceExistsAsync(input.SourceRef, cancellationToken))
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
                ? confirmed with { ForecastBillingMonth = null }
                : input.Card
        };

        var issues = GetReviewIssues(movement, accountId);
        var referenceStatus = IngestionReferenceStatus.Unbound;
        if (accountId.HasValue)
        {
            bool isNew = await references.RegisterMovementReferenceAsync(
                input.SourceRef, input.ExternalAccountRef, input.ExternalMovementRef, cancellationToken);
            referenceStatus = isNew ? IngestionReferenceStatus.New : IngestionReferenceStatus.Existing;
        }
        DateOnly? referenceDate = movement.Card is { } card ? card.BillingDueDate : movement.MovementDate;
        DateOnly? consolidationMonth = issues.Count == 0 && referenceDate is { } date
            ? new DateOnly(date.Year, date.Month, IngestionMovementRules.MonthStartDay)
            : null;
        var candidate = new IngestionReconciliationCandidate(movement, accountId, consolidationMonth, referenceStatus);

        return new(issues.Count == 0 ? IngestionNormalizationStatus.Ready : IngestionNormalizationStatus.NeedsReview,
            candidate, issues);
    }

    private static List<IngestionIssue> GetReviewIssues(IngestionMovementInput movement, int? accountId)
    {
        List<IngestionIssue> issues = [];
        if (accountId is null)
        {
            issues.Add(new(nameof(movement.ExternalAccountRef), IngestionIssueCode.UnlinkedAccount));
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
        return issues;
    }
}
