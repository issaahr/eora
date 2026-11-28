namespace HouseholdExpenseManager.Api.DTOs.Transaction.Response;

public sealed record MonthlyHistoryResponse(
    IReadOnlyList<AccountTransactionResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    string IncomeDecimal,
    string ExpenseDecimal,
    string NetMovementDecimal
);
