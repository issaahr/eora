using HouseholdExpenseManager.Api.Enums;

namespace HouseholdExpenseManager.Api.DTOs.Transaction.Response;

public sealed record AccountTransactionResponse(
    int Id,
    int AccountId,
    string AccountName,
    string Description,
    decimal Amount,
    TransactionType Type,
    DateOnly TransactionDate,
    bool IsManualExpense
);
