using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Eora.Api.Enums;

namespace Eora.Api.DTOs.Ingestion;

[JsonConverter(typeof(JsonStringEnumConverter<ImportItemStatus>))]
public enum ImportItemStatus
{
    Pending = 1,
    Imported,
    AlreadyImported,
    Provisional,
    NeedsReview,
    PossibleDuplicate,
    Invalid,
    Failed,
    ReviewedOutsideLedger
}

[JsonConverter(typeof(JsonStringEnumConverter<ImportItemReason>))]
public enum ImportItemReason
{
    SourceMovementChanged = 1,
    LedgerEntryRemoved,
    PossibleDuplicate,
    BillCoverageIncomplete,
    ProcessingFailed,
    BillPaymentConflict,
    SourceChangeDismissed,
    SourceChangeSuperseded
}

[JsonConverter(typeof(JsonStringEnumConverter<ImportReviewDecision>))]
public enum ImportReviewDecision
{
    MatchExisting = 1,
    KeepSeparate
}

[JsonConverter(typeof(JsonStringEnumConverter<CardOperationDecision>))]
public enum CardOperationDecision { Purchase = 1, CreditCashback, RecordBillPayment, RecordReversal, RecordAdjustment }

public sealed record ReviewCardOperationRequest(CardOperationDecision Decision);

public sealed record ImportBatchSummary(
    Guid Id, DateTimeOffset CreatedAt, DateTimeOffset? LastAttemptAt, int ItemCount,
    int AppliedCount, int PendingCount, int ReviewCount, int FailureCount);

public sealed record ImportBatchPage(int Page, IReadOnlyList<ImportBatchSummary> Items, bool HasNext);

public sealed record ImportMatch(
    int Id, string Description, string AmountDecimal, DateOnly? Date, DateOnly? BillingDueDateToApply, bool IsStricken = false);

public sealed record ImportMatchPage(IReadOnlyList<ImportMatch> Matches, bool HasNext);

public sealed record ImportFinancialValues(string AmountDecimal, DateOnly? Date, DateOnly? BillingDueDate,
    DateOnly? ReviewedBillingMonth = null, DateOnly? BillingForecastMonth = null, string? Description = null);
public sealed record ImportSourceChange(uint Version, ImportFinancialValues Current, ImportFinancialValues Proposed);

public sealed record ImportItemResult(
    int Number, string Description, string AmountDecimal, string Currency, DateOnly Date, DateOnly? ForecastBillingMonth,
    ImportItemStatus Status, int Attempts, int? TransactionId, ImportItemReason? Reason,
    IReadOnlyList<IngestionIssue> Issues, IReadOnlyList<ImportMatch> Matches, bool CanConfirmBillingDate = false,
    ImportSourceChange? SourceChange = null, CardMonthReviewOption? BillingMonthReview = null,
    BillingForecastEvidence? BillingForecastEvidence = null,
    IReadOnlyList<CardOperationDecision>? OperationChoices = null, CardOperationDecision? ReviewedOperation = null,
    DateOnly? SourceStatementMonth = null, Guid? CurrentReviewBatch = null, StatementMonthIssue? MonthIssue = null,
    bool HasMoreMatches = false);

public sealed record BatchRefreshResult(int Reobserved, IReadOnlyList<int> MissingItems);
public sealed record ImportBatchDetail(ImportBatchSummary Batch, IReadOnlyList<ImportItemResult> Items,
    BatchRefreshResult? Refresh = null);

public sealed record ResolveImportItemRequest(ImportReviewDecision Decision, int? TransactionId);
public sealed record ConfirmImportBillingDateRequest(DateOnly BillingDueDate);
public sealed record ReviewCardMonthRequest(DateOnly Month, uint? Version = null);
public sealed record ReviewCardMonthSelection(int Number, uint? Version);
public sealed record ReviewCardMonthBatchRequest(DateOnly Month, IReadOnlyList<ReviewCardMonthSelection> Items);
public sealed record CardMonthReviewOption(DateOnly? Month, DateOnly PurchaseDate, uint? Version);
public sealed record ResolveImportSourceChangeRequest([property: Required] bool? AcceptUpdate, [property: Required] uint? Version);
