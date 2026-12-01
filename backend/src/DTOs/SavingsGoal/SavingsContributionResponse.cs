namespace HouseholdExpenseManager.Api.DTOs.SavingsGoal;

public sealed record SavingsContributionResponse(
    Guid Id, string AmountDecimal, SavingsTransferResponse? Transfer, Guid Version, DateTimeOffset? CancelledAt);

public sealed record SavingsTransferResponse(int Id, string Description, DateOnly Date, string AmountDecimal);

public sealed record SavingsTransferPage(IReadOnlyList<SavingsTransferResponse> Items, bool HasNext);
