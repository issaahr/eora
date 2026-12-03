using HouseholdExpenseManager.Api.Enums;

namespace HouseholdExpenseManager.Api.Entities.Ingestion;

internal enum CardMonthDecisionKind { Assigned = 1, Confirmed, Corrected, SourceConfirmed, SourceCorrected }

internal sealed class CardMonthDecision
{
    public long Id { get; init; }
    public Guid WorkspaceId { get; init; }
    public int TransactionId { get; init; }
    public Guid? BatchId { get; init; }
    public int? ItemNumber { get; init; }
    public DateOnly? PreviousMonth { get; init; }
    public DateOnly? SuggestedMonth { get; init; }
    public BillingForecastEvidence? SuggestionEvidence { get; init; }
    public int? SuggestionRuleVersion { get; init; }
    public DateOnly SelectedMonth { get; init; }
    public CardMonthDecisionKind Kind { get; init; }
    public DateTimeOffset DecidedAt { get; init; }
}
