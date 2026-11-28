namespace HouseholdExpenseManager.Api.DTOs.Transaction.Request;

public sealed record ManualTransferRequest(
    int AccountId,
    int DestinationAccountId,
    string Description,
    decimal Amount,
    DateOnly TransactionDate
) : ManualExpenseRequest(AccountId, Description, Amount, TransactionDate);
