namespace HouseholdExpenseManager.Api.DTOs.Transaction.Request;

public sealed record ManualExpenseRequest(
    int AccountId,
    string Description,
    decimal Amount,
    DateOnly TransactionDate
);
