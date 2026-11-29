namespace HouseholdExpenseManager.Api.DTOs.Transaction.Response;

public sealed record TransactionCategoryResponse(
    int TransactionId,
    int? CategoryId,
    string? CategoryName,
    bool CategoryManuallySet,
    uint Version
);
