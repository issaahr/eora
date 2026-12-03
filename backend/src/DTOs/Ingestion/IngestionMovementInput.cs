using HouseholdExpenseManager.Api.Enums;

namespace HouseholdExpenseManager.Api.DTOs.Ingestion;

public enum IngestionDirection { Debit = 1, Credit = 2 }
public enum IngestionSettlementStatus { Pending = 1, Settled = 2 }
public enum IngestionOperationHint { CardCharge = 1, CardBillPayment = 2, CardAdjustment = 3, CardCashback = 4, CardReversal = 5 }
public enum IngestionBillingStatus { Unknown = 1, Forecast = 2, Confirmed = 3 }

public enum StatementMonthIssue { ConflictingDates, UnresolvedBill, HistoricalCycleUnavailable }

public sealed record IngestionCardInput(
    IngestionBillingStatus BillingStatus,
    DateOnly? PurchaseDate = null,
    int? InstallmentNumber = null,
    int? TotalInstallments = null,
    DateOnly? BillingDueDate = null,
    DateOnly? ForecastBillingMonth = null,
    BillingForecastEvidence? ForecastEvidence = null,
    int? ForecastRuleVersion = null, StatementMonthIssue? MonthIssue = null);

public sealed record IngestionBillPaymentInput(
    string PayerExternalAccountRef, DateOnly BillingDueDate, IReadOnlyList<string> ChargeReferences,
    IngestionPaymentDebitReference? PayerDebit = null);

public sealed record IngestionPaymentDebitReference(string ExternalMovementRef, DateOnly MovementDate);

/// <summary>Movimento que o adaptador já traduziu para o vocabulário do Eora.</summary>
public sealed record IngestionMovementInput(
    Guid SourceRef,
    string ExternalAccountRef,
    string ExternalMovementRef,
    DateOnly MovementDate,
    string Description,
    IngestionDirection Direction,
    decimal Amount,
    string Currency,
    IngestionSettlementStatus? SettlementStatus = null,
    string? SuggestedCategory = null,
    IngestionOperationHint? OperationHint = null,
    IngestionCardInput? Card = null,
    IngestionBillPaymentInput? BillPayment = null,
    IngestionCardInput? StatementEvidence = null,
    CardOperationDecision? ReviewedOperation = null);
