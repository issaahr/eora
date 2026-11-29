namespace HouseholdExpenseManager.Api.DTOs.Transaction.Response;

public sealed record MonthlyInsightsResponse(
    DateOnly Month,
    string IncomeDecimal,
    string ExpenseDecimal,
    string NetMovementDecimal,
    string UncategorizedExpenseDecimal,
    IReadOnlyList<MonthlyCategorySpendingResponse> Categories,
    MonthlySpendingComparisonResponse? Comparison);

public sealed record MonthlyCategorySpendingResponse(
    int CategoryId,
    string CategoryName,
    string ExpenseDecimal);

public sealed record MonthlySpendingComparisonResponse(
    DateOnly PreviousMonth,
    IReadOnlyList<MonthlyCategoryChangeResponse> CategoryChanges,
    IReadOnlyList<MonthlyCategoryChangeResponse> LargestIncreases);

public sealed record MonthlyCategoryChangeResponse(
    int CategoryId,
    string CategoryName,
    string CurrentExpenseDecimal,
    string PreviousExpenseDecimal,
    string ChangeDecimal);
