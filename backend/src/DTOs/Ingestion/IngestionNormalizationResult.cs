using System.Text.Json.Serialization;

namespace HouseholdExpenseManager.Api.DTOs.Ingestion;

public enum IngestionNormalizationStatus { Ready = 1, NeedsReview = 2, Invalid = 3 }
public enum IngestionReferenceStatus { Unbound = 1, New = 2, Existing = 3 }

[JsonConverter(typeof(JsonStringEnumConverter<IngestionIssueCode>))]
public enum IngestionIssueCode
{
    InvalidSourceReference,
    InvalidExternalReference,
    InvalidMovementDate,
    InvalidDescription,
    InvalidDirection,
    InvalidAmount,
    InvalidCurrency,
    InvalidSettlementStatus,
    InvalidOperationHint,
    InvalidCardDetails,
    InvalidBillingDetails,
    InvalidInstallments,
    SourceUnavailable,
    UnlinkedAccount,
    LedgerCurrencyUnavailable,
    UnknownBillingMonth,
    BillPaymentNeedsReconciliation,
    UnclassifiedAccount,
    MissingCardDetails,
    AccountKindMismatch,
    InvalidSuggestedCategory,
    InvalidBillPaymentEvidence,
    CardAdjustmentNeedsReconciliation
}

public sealed record IngestionIssue(string Field, IngestionIssueCode Code);

/// <summary>Movimento avaliado e contexto necessários para a reconciliação.</summary>
public sealed record IngestionReconciliationCandidate(
    IngestionMovementInput Movement,
    int? AccountId,
    DateOnly? ConsolidationMonth,
    IngestionReferenceStatus ReferenceStatus);

public sealed record IngestionNormalizationResult(
    IngestionNormalizationStatus Status,
    IngestionReconciliationCandidate? Candidate,
    IReadOnlyList<IngestionIssue> Issues);
