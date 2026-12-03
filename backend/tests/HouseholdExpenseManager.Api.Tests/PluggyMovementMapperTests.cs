using HouseholdExpenseManager.Api.Adapters.Pluggy;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Rules;
using Xunit;

namespace HouseholdExpenseManager.Api.Tests;

public sealed class PluggyMovementMapperTests
{
    [Theory]
    [InlineData("CASHBACK", "DEBIT", 40, IngestionOperationHint.CardCashback, IngestionDirection.Debit)]
    [InlineData("ESTORNO", "CREDIT", -40, IngestionOperationHint.CardReversal, IngestionDirection.Credit)]
    [InlineData("PAGAMENTO_FATURA", "DEBIT", 40, IngestionOperationHint.CardBillPayment, IngestionDirection.Credit)]
    [InlineData("PAGAMENTO_FATURA", "CREDIT", -40, IngestionOperationHint.CardBillPayment, IngestionDirection.Credit)]
    [InlineData("TARIFA", "DEBIT", 40, IngestionOperationHint.CardCharge, IngestionDirection.Debit)]
    [InlineData("OUTROS", "DEBIT", -40, null, IngestionDirection.Debit)]
    [InlineData(null, "CREDIT", 40, null, IngestionDirection.Credit)]
    [InlineData("PAGAMENTO", "DEBIT", 40, IngestionOperationHint.CardCharge, IngestionDirection.Debit)]
    [InlineData("OPERACAO_NOVA", "DEBIT", 40, null, IngestionDirection.Debit)]
    public void ClassifiesCardOperationBeforeNormalizingAmount(string? operation, string type, int amount,
        IngestionOperationHint? expectedOperation, IngestionDirection expectedDirection)
    {
        var account = CardAccount();
        var transaction = Movement(account, type, amount) with { OperationType = operation };
        var mapped = PluggyMovementMapper.Map(Guid.NewGuid(), account, IngestionAccountKind.CreditCard,
            transaction, new Dictionary<Guid, CardStatementCycle>(), TestConnector(sandbox: true, openFinance: true));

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
            transaction, new Dictionary<Guid, CardStatementCycle>(), TestConnector(sandbox, openFinance));

        Assert.Equal(isPurchase ? IngestionOperationHint.CardCharge : null, mapped.OperationHint);
        Assert.Equal(isPurchase ? IngestionDirection.Debit : IngestionDirection.Credit, mapped.Direction);
    }

    [Theory]
    [InlineData("DEBIT", IngestionDirection.Debit)]
    [InlineData("CREDIT", IngestionDirection.Credit)]
    [InlineData("1", null)]
    [InlineData("DIRECAO_NOVA", null)]
    [InlineData(null, null)]
    public void TranslatesOnlyKnownProviderDirections(string? value, IngestionDirection? expected)
    {
        Assert.Equal(expected, PluggyWireValues.ParseDirection(value));
    }

    [Theory]
    [InlineData("2025-12-29", null, "2026-01-01")]
    [InlineData(null, "2025-12-29", "2026-01-01")]
    [InlineData(null, "2026-01-01", null)]
    [InlineData("2026-01-02", null, null)]
    [InlineData("2026-01-11", null, null)]
    public void EstimatesOnlyWithinConsecutiveKnownCycles(string? posted, string? movementDate, string? month)
    {
        var calendar = new[]
        {
            new CardStatementCycle(new(2025, 12, 2), new(2025, 12, 9)),
            new CardStatementCycle(new(2026, 1, 2), new(2026, 1, 9)),
            new CardStatementCycle(new(2026, 3, 2), new(2026, 3, 9))
        };
        Assert.Equal(PluggyMovementMapper.CivilDate(month),
            CardStatementCycle.EstimateMonth(calendar, PluggyMovementMapper.CivilDate(posted),
                PluggyMovementMapper.CivilDate(movementDate)));
    }

    [Fact]
    public void KeepsStatementEvidenceForAnUnclassifiedCredit()
    {
        var account = CardAccount();
        var billId = Guid.NewGuid();
        var movement = Movement(account, "CREDIT", -10) with { CreditCardMetadata = new(billId, null, null, null, null) };
        var mapped = PluggyMovementMapper.Map(Guid.NewGuid(), account, IngestionAccountKind.CreditCard, movement,
            new Dictionary<Guid, CardStatementCycle> { [billId] = new(null, new(2025, 5, 9)) }, TestConnector(true, false));
        Assert.Null(mapped.OperationHint);
        Assert.Equal(new DateOnly(2025, 5, 9), mapped.StatementEvidence?.BillingDueDate);
    }

    [Theory]
    [InlineData("2025-04-23", "2025-05-01")]
    [InlineData("2025-04-24", null)]
    [InlineData("2025-04-25", "2025-06-01")]
    public void UsesTheTwoHistoricalClosingsAroundPosting(string posting, string? expected)
    {
        var history = Enumerable.Range(0, 18).Select(index =>
            new CardStatementCycle(new DateOnly(2025, 3, 24).AddMonths(index),
                new DateOnly(2025, 4, index < 2 ? 2 : 7).AddMonths(index)));
        Assert.Equal(PluggyMovementMapper.CivilDate(expected),
            CardStatementCycle.EstimateMonth(history, PluggyMovementMapper.CivilDate(posting), null));
    }

    [Fact]
    public void ConflictingForecastsRequireTheStatementMonth()
    {
        var account = CardAccount();
        var movement = Movement(account, "DEBIT", 10) with
        {
            BillForecastDate = "2025-05-02",
            CreditCardMetadata = new(null, null, null, null, BillForecastDate: "2025-06-01")
        };
        var mapped = PluggyMovementMapper.Map(Guid.NewGuid(), account, IngestionAccountKind.CreditCard, movement,
            new Dictionary<Guid, CardStatementCycle>(), TestConnector(true, false));
        Assert.Equal(IngestionOperationHint.CardCharge, mapped.OperationHint);
        Assert.Equal(IngestionBillingStatus.Unknown, mapped.Card?.BillingStatus);
        Assert.Equal(StatementMonthIssue.ConflictingDates, mapped.Card?.MonthIssue);
    }

    private static PluggyAccount CardAccount() => new(Guid.NewGuid(), Guid.NewGuid(), "CREDIT", "CREDIT_CARD", "BRL");

    private static PluggyConnector TestConnector(bool sandbox, bool openFinance) =>
        new(Random.Shared.Next(100_000, 200_000), sandbox, openFinance);

    private static PluggyTransaction Movement(PluggyAccount account, string type, decimal amount) =>
        new(Guid.NewGuid(), account.Id, "2025-04-29T00:00:00Z", "Movimento fictício", amount, type,
            "BRL", "POSTED", null, null, null);
}
