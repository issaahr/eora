using System.Text.Json.Serialization;

namespace HouseholdExpenseManager.Api.DTOs.Transaction.Request;

public sealed record ManualExpenseRequest(
    int AccountId,
    string Description,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] decimal Amount,
    DateOnly TransactionDate
);
