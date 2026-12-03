using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Enums;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal enum PluggyOperation
{
    Unspecified,
    Unrecognized,
    Purchase,
    BillPayment,
    Cashback,
    Reversal,
    Fee,
    Other
}

internal enum PluggyItemState { Unavailable, Updated, RequiresReauthorization }

/// <summary>Traduz os valores textuais da API Pluggy antes de aplicar as regras de ingestão.</summary>
internal static class PluggyWireValues
{
    internal static IngestionDirection? ParseDirection(string? value) => value switch
    {
        "DEBIT" => IngestionDirection.Debit,
        "CREDIT" => IngestionDirection.Credit,
        _ => null
    };

    internal static IngestionSettlementStatus? ParseSettlementStatus(string? value) => value switch
    {
        "PENDING" => IngestionSettlementStatus.Pending,
        "POSTED" => IngestionSettlementStatus.Settled,
        _ => null
    };

    internal static IngestionAccountKind ParseAccountKind(string? type, string? subtype) => (type, subtype) switch
    {
        ("BANK", _) => IngestionAccountKind.BankAccount,
        ("CREDIT", "CREDIT_CARD") => IngestionAccountKind.CreditCard,
        _ => IngestionAccountKind.Unclassified
    };

    internal static PluggyOperation ParseOperation(string? value) => value switch
    {
        null or "" => PluggyOperation.Unspecified,
        "PAGAMENTO" => PluggyOperation.Purchase,
        "PAGAMENTO_FATURA" => PluggyOperation.BillPayment,
        "CASHBACK" => PluggyOperation.Cashback,
        "ESTORNO" => PluggyOperation.Reversal,
        "TARIFA" => PluggyOperation.Fee,
        "OUTROS" => PluggyOperation.Other,
        _ => PluggyOperation.Unrecognized
    };

    internal static PluggyItemState ParseItemState(string? value) => value switch
    {
        "UPDATED" => PluggyItemState.Updated,
        "LOGIN_ERROR" or "WAITING_USER_INPUT" or "WAITING_USER_ACTION" => PluggyItemState.RequiresReauthorization,
        _ => PluggyItemState.Unavailable
    };

    internal static bool IsBillPaymentCategory(string? value) => value == "Credit card payment";

    internal static bool IsInstallmentPayment(string? value) => value is "INSTALLMENT" or "A_PRAZO";

    internal static bool TriggersSync(string? value) => value is "item/updated" or "item/created" or "item/error" or
        "transactions/created" or "transactions/updated";

    internal static bool ReportsConnectedItem(string? value) => value is "item/created" or "item/updated";
}
