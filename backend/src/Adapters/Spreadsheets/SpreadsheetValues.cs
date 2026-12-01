using System.Globalization;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Entities;

namespace HouseholdExpenseManager.Api.Adapters.Spreadsheets;

internal static class SpreadsheetValues
{
    public static readonly CultureInfo Brazilian = CultureInfo.GetCultureInfo("pt-BR");

    public static bool TryDate(string value, out DateOnly date) =>
        DateOnly.TryParseExact(value, SpreadsheetReader.DateFormat, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out date) && date != DateOnly.MinValue;

    public static bool TryAmount(string value, out decimal amount)
    {
        amount = default;
        string[] parts = value.Split(',');
        return parts.Length <= 2 && parts.All(part => part.Length > 0 && part.All(char.IsAsciiDigit)) &&
            parts[0].TrimStart('0').Length <= Transaction.AmountPrecision - Transaction.AmountScale &&
            (parts.Length == 1 || parts[1].TrimEnd('0').Length <= Transaction.AmountScale) &&
            decimal.TryParse(value, NumberStyles.AllowDecimalPoint, Brazilian, out amount);
    }

    public static IngestionDirection? Direction(string value) => value.ToLowerInvariant() switch
    {
        SpreadsheetReader.Debit => IngestionDirection.Debit,
        SpreadsheetReader.Credit => IngestionDirection.Credit,
        _ => null
    };
}
