namespace HouseholdExpenseManager.Api.DTOs.Transaction.Response;

public sealed record MonthlyInsightsResponse(
    DateOnly Month,
    string IncomeDecimal,
    string ExpenseDecimal,
    string NetMovementDecimal,
    string UncategorizedExpenseDecimal,
    IReadOnlyList<MonthlyCategorySpendingResponse> Categories);

public sealed record MonthlyCategorySpendingResponse(
    int CategoryId,
    string CategoryName,
    string ExpenseDecimal);
