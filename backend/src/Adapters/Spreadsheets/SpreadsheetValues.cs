using System.Globalization;
using System.Text.RegularExpressions;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Entities;

namespace HouseholdExpenseManager.Api.Adapters.Spreadsheets;

internal static class SpreadsheetValues
{
    public static readonly CultureInfo Brazilian = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly Regex ExcelNumber = new(@"\A[+-]?([0-9]*)(?:\.([0-9]*))?(?:[Ee]([+-]?[0-9]+))?\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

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

    public static bool TryExcelAmount(string value, out decimal amount) =>
        TryExactExcelNumber(value, Transaction.AmountPrecision - Transaction.AmountScale, Transaction.AmountScale, out amount);

    public static bool TryExactExcelNumber(string value, int integerDigits, int scale, out decimal number)
    {
        number = default;
        Match match = ExcelNumber.Match(value);
        if (!match.Success) return false;
        string whole = match.Groups[1].Value;
        string fraction = match.Groups[2].Value;
        int exponent = 0;
        if (whole.Length + fraction.Length == 0 || (match.Groups[3].Success &&
            !int.TryParse(match.Groups[3].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent)))
        {
            return false;
        }

        string digits = whole + fraction;
        int first = digits.Length - digits.TrimStart('0').Length;
        if (first == digits.Length) return true;
        int last = digits.TrimEnd('0').Length;
        long point = (long)whole.Length + exponent;
        return point - first <= integerDigits && last - point <= scale &&
            decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
    }

    public static IngestionDirection? Direction(string value) => value.ToLowerInvariant() switch
    {
        SpreadsheetReader.Debit => IngestionDirection.Debit,
        SpreadsheetReader.Credit => IngestionDirection.Credit,
        _ => null
    };
}
