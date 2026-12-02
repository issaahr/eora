using System.Globalization;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Enums;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal static class PluggyMovementMapper
{
    internal static readonly TimeZoneInfo Fortaleza = TimeZoneInfo.FindSystemTimeZoneById("America/Fortaleza");

    internal static IngestionMovementInput Map(Guid sourceId, PluggyAccount account, IngestionAccountKind kind,
        PluggyTransaction movement, IReadOnlyDictionary<Guid, DateOnly> billDates)
    {
        if (movement.AccountId != account.Id || movement.Id == Guid.Empty)
        {
            throw new PluggyReadException();
        }
        DateOnly? date = CivilDate(movement.Date);
        if (movement.Date is { Length: > 10 } raw && !raw.EndsWith("T00:00:00.000Z", StringComparison.Ordinal) &&
            DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var instant))
        {
            date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, Fortaleza).DateTime);
        }
        bool cardAccount = kind == IngestionAccountKind.CreditCard;
        var direction = cardAccount ? movement.Amount > 0 ? IngestionDirection.Debit : IngestionDirection.Credit
            : movement.Type switch
            {
                "DEBIT" => IngestionDirection.Debit,
                "CREDIT" => IngestionDirection.Credit,
                _ => default
            };
        IngestionCardInput? card = null;
        if (cardAccount && direction == IngestionDirection.Debit)
        {
            var metadata = movement.CreditCardMetadata;
            DateOnly? due = metadata?.BillId is Guid bill && billDates.TryGetValue(bill, out DateOnly confirmed)
                ? confirmed : null;
            DateOnly? forecast = CivilDate(metadata?.BillForecastDate ?? movement.BillForecastDate);
            card = new(due.HasValue ? IngestionBillingStatus.Confirmed
                    : forecast.HasValue ? IngestionBillingStatus.Forecast : IngestionBillingStatus.Unknown,
                CivilDate(metadata?.PurchaseDate), metadata?.InstallmentNumber, metadata?.TotalInstallments, due,
                due is null && forecast is DateOnly month ? new DateOnly(month.Year, month.Month, 1) : null);
        }
        return new(sourceId, account.Id.ToString("D"), movement.Id.ToString("D"), date ?? DateOnly.MinValue,
            movement.Description ?? "", direction, Math.Abs(movement.Amount), movement.CurrencyCode ?? account.CurrencyCode ?? "",
            movement.Status switch
            {
                "PENDING" => IngestionSettlementStatus.Pending,
                "POSTED" => IngestionSettlementStatus.Settled,
                _ => null
            }, movement.Category, card is null ? null : IngestionOperationHint.CardCharge, card);
    }

    internal static DateOnly? CivilDate(string? value) =>
        value is { Length: >= 10 } &&
        DateOnly.TryParseExact(value.AsSpan(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day : null;
}
