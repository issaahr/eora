using System.Text.Json.Serialization;

namespace Eora.Api.DTOs.Transaction.Request;

public record ManualTransactionRequest(
    int AccountId,
    string Description,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] decimal Amount,
    DateOnly TransactionDate,
    DateOnly? BillingDueDate = null,
    bool ClearBillingDueDate = false
);
