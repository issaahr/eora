using System.Globalization;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Rules;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal static class PluggyMovementMapper
{
    internal static readonly TimeZoneInfo Fortaleza = TimeZoneInfo.FindSystemTimeZoneById("America/Fortaleza");

    /// <summary>Traduz uma movimentação do Pluggy para o contrato de ingestão do Eora.</summary>
    /// <param name="sourceId">Origem interna vinculada ao item.</param>
    /// <param name="account">Conta externa à qual o movimento pertence.</param>
    /// <param name="kind">Tipo interno da conta.</param>
    /// <param name="movement">Observação recebida do provedor.</param>
    /// <param name="statements">Fechamentos e vencimentos das faturas da conta consultada.</param>
    /// <param name="connector">Conector verificado do item.</param>
    /// <returns>Movimento normalizado para validação e reconciliação.</returns>
    internal static IngestionMovementInput Map(Guid sourceId, PluggyAccount account, IngestionAccountKind kind,
        PluggyTransaction movement, IReadOnlyDictionary<Guid, CardStatementCycle> statements, PluggyConnector connector)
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
        var direction = PluggyWireValues.ParseDirection(movement.Type);
        var providerOperation = PluggyWireValues.ParseOperation(movement.OperationType);
        var operation = ClassifyOperation(movement, cardAccount, direction, providerOperation, connector);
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
            card = MapCard(movement, date, statements);
        }
        return new(sourceId, account.Id.ToString("D"), movement.Id.ToString("D"), date ?? DateOnly.MinValue,
            movement.Description ?? "", direction.GetValueOrDefault(), Math.Abs(movement.Amount),
            movement.CurrencyCode ?? account.CurrencyCode ?? "", PluggyWireValues.ParseSettlementStatus(movement.Status),
            movement.Category, operation, card, StatementEvidence: cardAccount && card is null
                ? MapCard(movement, date, statements) : null);
    }

    private static IngestionCardInput MapCard(PluggyTransaction movement, DateOnly? movementDate,
        IReadOnlyDictionary<Guid, CardStatementCycle> statements)
    {
        var metadata = movement.CreditCardMetadata;
        var purchase = CivilDate(metadata?.PurchaseDate);
        if (metadata?.BillId is Guid bill && statements.TryGetValue(bill, out var statement))
        {
            return new(IngestionBillingStatus.Confirmed, purchase, metadata.InstallmentNumber,
                metadata.TotalInstallments, statement.DueDate);
        }

        DateOnly? posting = CivilDate(metadata?.BillPostDate);
        var metadataMonth = ForecastMonth(metadata?.BillForecastDate);
        var transactionMonth = ForecastMonth(movement.BillForecastDate);
        DateOnly? explicitMonth = metadataMonth ?? transactionMonth;
        // Uma parcela pode usar a data original da compra, que não identifica o ciclo da cobrança.
        bool useMovementDate = metadata is not { BillId: not null } &&
            metadata is not { InstallmentNumber: > 1 } && metadata is not { TotalInstallments: > 1 } &&
            !PluggyWireValues.IsInstallmentPayment(metadata?.PaymentType);
        DateOnly? inferred = CardStatementCycle.EstimateMonth(statements.Values, posting,
            useMovementDate ? movementDate : null);
        var forecast = explicitMonth ?? inferred;
        var earliest = purchase ?? (useMovementDate ? movementDate : null);
        bool conflict = inferred.HasValue && explicitMonth.HasValue && inferred != explicitMonth ||
            metadataMonth.HasValue && transactionMonth.HasValue && metadataMonth != transactionMonth ||
            earliest.HasValue && forecast < CardStatementCycle.StartOfMonth(earliest.Value);
        if (conflict) forecast = null;
        StatementMonthIssue? issue = forecast.HasValue ? null : conflict ? StatementMonthIssue.ConflictingDates :
            metadata?.BillId != null ? StatementMonthIssue.UnresolvedBill : StatementMonthIssue.HistoricalCycleUnavailable;

        BillingForecastEvidence? evidence = forecast is null ? null : explicitMonth.HasValue ? BillingForecastEvidence.ProviderForecast :
            posting.HasValue ? BillingForecastEvidence.StatementPostingDate : BillingForecastEvidence.MovementDate;
        return new(forecast.HasValue ? IngestionBillingStatus.Forecast : IngestionBillingStatus.Unknown,
            purchase, metadata?.InstallmentNumber, metadata?.TotalInstallments, ForecastBillingMonth: forecast,
            ForecastEvidence: evidence, ForecastRuleVersion: evidence.HasValue ? CardStatementCycle.EstimationRuleVersion : null,
            MonthIssue: issue);
    }

    private static DateOnly? ForecastMonth(string? value)
    {
        var date = CivilDate(value is { Length: 7 } ? value + "-01" : value);
        return date is { } month && month != DateOnly.MinValue ? CardStatementCycle.StartOfMonth(month) : null;
    }

    private static IngestionOperationHint? ClassifyOperation(PluggyTransaction movement, bool cardAccount,
        IngestionDirection? direction, PluggyOperation operation, PluggyConnector connector)
    {
        if (operation == PluggyOperation.BillPayment ||
            operation == PluggyOperation.Unspecified && PluggyWireValues.IsBillPaymentCategory(movement.Category) &&
            (cardAccount ? direction == IngestionDirection.Credit : direction == IngestionDirection.Debit)) return IngestionOperationHint.CardBillPayment;
        if (!cardAccount) return null;

        return operation switch
        {
            PluggyOperation.Cashback => IngestionOperationHint.CardCashback,
            PluggyOperation.Reversal => IngestionOperationHint.CardReversal,
            PluggyOperation.Purchase => IngestionOperationHint.CardCharge,
            PluggyOperation.Unspecified or PluggyOperation.Fee when direction == IngestionDirection.Debit =>
                IngestionOperationHint.CardCharge,
            // O Sandbox básico pode enviar parcelas de compra como créditos negativos.
            PluggyOperation.Unspecified when connector is { IsSandbox: true, IsOpenFinance: false } &&
                direction == IngestionDirection.Credit && movement.Amount < 0 &&
                movement.CreditCardMetadata is { InstallmentNumber: > 0 and var number, TotalInstallments: > 1 and var total } &&
                number <= total => IngestionOperationHint.CardCharge,
            _ => null
        };
    }

    /// <summary>Lê a data civil de um campo de data ou timestamp do Pluggy preservando o dia informado.</summary>
    /// <param name="value">Valor devolvido pelo provedor.</param>
    /// <returns>Data civil válida ou nulo.</returns>
    internal static DateOnly? CivilDate(string? value) =>
        value is { Length: >= 10 } &&
        DateOnly.TryParseExact(value.AsSpan(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day : null;
}
