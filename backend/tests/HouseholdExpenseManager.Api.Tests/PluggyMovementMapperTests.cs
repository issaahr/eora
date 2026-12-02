using HouseholdExpenseManager.Api.Adapters.Pluggy;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Enums;
using Xunit;

namespace HouseholdExpenseManager.Api.Tests;

public sealed class PluggyMovementMapperTests
{
    [Theory]
    [InlineData("CASHBACK", "DEBIT", 40, IngestionOperationHint.CardAdjustment, IngestionDirection.Debit)]
    [InlineData("ESTORNO", "CREDIT", -40, IngestionOperationHint.CardAdjustment, IngestionDirection.Credit)]
    [InlineData("PAGAMENTO_FATURA", "DEBIT", 40, IngestionOperationHint.CardBillPayment, IngestionDirection.Credit)]
    [InlineData("PAGAMENTO_FATURA", "CREDIT", -40, IngestionOperationHint.CardBillPayment, IngestionDirection.Credit)]
    [InlineData("TARIFA", "DEBIT", 40, IngestionOperationHint.CardCharge, IngestionDirection.Debit)]
    [InlineData("OUTROS", "DEBIT", -40, IngestionOperationHint.CardCharge, IngestionDirection.Debit)]
    [InlineData(null, "CREDIT", 40, null, IngestionDirection.Credit)]
    [InlineData("PAGAMENTO", "DEBIT", 40, null, IngestionDirection.Debit)]
    public void ClassifiesCardOperationBeforeNormalizingAmount(string? operation, string type, int amount,
        IngestionOperationHint? expectedOperation, IngestionDirection expectedDirection)
    {
        var account = CardAccount();
        var transaction = Movement(account, type, amount) with { OperationType = operation };
        var mapped = PluggyMovementMapper.Map(Guid.NewGuid(), account, IngestionAccountKind.CreditCard,
            transaction, new Dictionary<Guid, DateOnly>(), new(1, true, true));

        Assert.Equal(expectedOperation, mapped.OperationHint);
        Assert.Equal(expectedDirection, mapped.Direction);
        Assert.Equal(Math.Abs(amount), mapped.Amount);
        Assert.Equal(expectedOperation == IngestionOperationHint.CardCharge, mapped.Card is not null);
    }

    [Theory]
    [InlineData(true, false, 2, 3, true)]
    [InlineData(true, false, 4, 3, false)]
    [InlineData(true, false, null, null, false)]
    [InlineData(true, true, 2, 3, false)]
    [InlineData(false, false, 2, 3, false)]
    public void RequiresSandboxAndInstallmentEvidenceToInterpretNegativeCreditAsPurchase(
        bool sandbox, bool openFinance, int? installment, int? total, bool isPurchase)
    {
        var account = CardAccount();
        var transaction = Movement(account, "CREDIT", -40) with
        {
            CreditCardMetadata = new(null, null, installment, total, null)
        };
        var mapped = PluggyMovementMapper.Map(Guid.NewGuid(), account, IngestionAccountKind.CreditCard,
            transaction, new Dictionary<Guid, DateOnly>(), new(1, sandbox, openFinance));

        Assert.Equal(isPurchase ? IngestionOperationHint.CardCharge : null, mapped.OperationHint);
        Assert.Equal(isPurchase ? IngestionDirection.Debit : IngestionDirection.Credit, mapped.Direction);
    }

    private static PluggyAccount CardAccount() => new(Guid.NewGuid(), Guid.NewGuid(), "CREDIT", "CREDIT_CARD", "BRL");

    private static PluggyTransaction Movement(PluggyAccount account, string type, decimal amount) =>
        new(Guid.NewGuid(), account.Id, "2025-04-29T00:00:00Z", "Movimento fictício", amount, type,
            "BRL", "POSTED", null, null, null);
}
