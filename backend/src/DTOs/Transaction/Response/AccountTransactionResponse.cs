using System.Globalization;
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
)
{
    /// <summary>
    /// Valor exato em BRL, como texto decimal com ponto e duas casas.
    /// </summary>
    public string AmountDecimal => Amount.ToString("0.00", CultureInfo.InvariantCulture);
}
