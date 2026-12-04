using System.Globalization;
using System.Text.Json.Serialization;
using Eora.Api.Enums;

namespace Eora.Api.DTOs.Transaction.Response;

public sealed record AccountTransactionResponse(
    int Id,
    int AccountId,
    string AccountName,
    string Description,
    decimal Amount,
    TransactionType Type,
    DateOnly TransactionDate,
    bool IsManualExpense,
    int? DestinationAccountId = null,
    string? DestinationAccountName = null,
    bool IsManualTransfer = false,
    bool IsManualIncome = false,
    int? CategoryId = null,
    string? CategoryName = null,
    bool CategoryManuallySet = false,
    uint Version = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateOnly? BillingDueDate = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool IsBillingPending = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateOnly? BillingForecastMonth = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateOnly? ReviewedBillingMonth = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool CanReviewBillingMonth = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] BillingForecastEvidence? BillingForecastEvidence = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool IsImported = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool IsStricken = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool IsBankLinked = false
)
{
    /// <summary>
    /// Valor exato em BRL, como texto decimal com ponto e duas casas.
    /// </summary>
    public string AmountDecimal => Amount.ToString("0.00", CultureInfo.InvariantCulture);
}
