using System.Globalization;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Enums;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal static class PluggyMovementMapper
{
    internal static readonly TimeZoneInfo Fortaleza = TimeZoneInfo.FindSystemTimeZoneById("America/Fortaleza");

    /// <summary>Traduz uma movimentação do Pluggy para o contrato de ingestão do Eora.</summary>
    /// <param name="sourceId">Origem interna vinculada ao item.</param>
    /// <param name="account">Conta externa à qual o movimento pertence.</param>
    /// <param name="kind">Tipo interno da conta.</param>
    /// <param name="movement">Observação recebida do provedor.</param>
    /// <param name="billDates">Vencimentos das faturas da conta consultada.</param>
    /// <param name="connector">Conector verificado do item.</param>
    /// <returns>Movimento normalizado para validação e reconciliação.</returns>
    internal static IngestionMovementInput Map(Guid sourceId, PluggyAccount account, IngestionAccountKind kind,
        PluggyTransaction movement, IReadOnlyDictionary<Guid, DateOnly> billDates, PluggyConnector connector)
    {
        if (movement.AccountId != account.Id || movement.Id == Guid.Empty)
        {
            throw new PluggyReadException();
        }
        DateOnly? date = CivilDate(movement.Date);
        if (movement.Date is { Length: > 10 } raw &&
            DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var instant))
        {
            date = instant.Offset == TimeSpan.Zero && instant.TimeOfDay == TimeSpan.Zero
                ? DateOnly.FromDateTime(instant.DateTime)
                : DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, Fortaleza).DateTime);
        }
        bool cardAccount = kind == IngestionAccountKind.CreditCard;
        var direction = movement.Type switch
        {
            "DEBIT" => IngestionDirection.Debit,
            "CREDIT" => IngestionDirection.Credit,
            _ => default
        };
        var operation = ClassifyOperation(movement, cardAccount, direction, connector);
        if (operation == IngestionOperationHint.CardCharge)
        {
            direction = IngestionDirection.Debit;
        }
        else if (cardAccount && operation == IngestionOperationHint.CardBillPayment)
        {
            direction = IngestionDirection.Credit;
        }
        IngestionCardInput? card = null;
        if (operation == IngestionOperationHint.CardCharge)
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
            }, movement.Category, operation, card);
    }

    private static IngestionOperationHint? ClassifyOperation(PluggyTransaction movement, bool cardAccount,
        IngestionDirection direction, PluggyConnector connector)
    {
        if (movement.OperationType == "PAGAMENTO_FATURA") return IngestionOperationHint.CardBillPayment;
        if (!cardAccount) return null;

        return movement.OperationType switch
        {
            "CASHBACK" or "ESTORNO" => IngestionOperationHint.CardAdjustment,
            null or "" or "OUTROS" or "TARIFA" when direction == IngestionDirection.Debit =>
                IngestionOperationHint.CardCharge,
            // O Sandbox básico pode enviar parcelas de compra como créditos negativos.
            null or "" when connector is { IsSandbox: true, IsOpenFinance: false } &&
                direction == IngestionDirection.Credit && movement.Amount < 0 &&
                movement.CreditCardMetadata is { InstallmentNumber: > 0 and var number, TotalInstallments: > 1 and var total } &&
                number <= total => IngestionOperationHint.CardCharge,
            _ => null
        };
    }

    internal static DateOnly? CivilDate(string? value) =>
        value is { Length: >= 10 } &&
        DateOnly.TryParseExact(value.AsSpan(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day : null;
}
