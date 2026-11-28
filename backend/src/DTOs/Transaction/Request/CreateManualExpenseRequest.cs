namespace HouseholdExpenseManager.Api.DTOs.Transaction.Request;

public sealed record CreateManualExpenseRequest(
    int AccountId,
    string Description,
    decimal Amount,
    DateOnly TransactionDate
);
