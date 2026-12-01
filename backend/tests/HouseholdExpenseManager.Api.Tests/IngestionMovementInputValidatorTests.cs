using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Validators.Ingestion;
using Xunit;

namespace HouseholdExpenseManager.Api.Tests;

public sealed class IngestionMovementInputValidatorTests
{
    [Theory]
    [InlineData("0.00")]
    [InlineData("-1.00")]
    [InlineData("1.001")]
    [InlineData("10000000000000000.00")]
    public void RejectsAmountsOutsideLedgerPrecision(string amount)
    {
        decimal value = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture);
        var result = new IngestionMovementInputValidator().Validate(CreateInput() with { Amount = value });
        Assert.Equal(nameof(IngestionIssueCode.InvalidAmount), Assert.Single(result.Errors).ErrorCode);
    }

    [Fact]
    public void RejectsCardMetadataThatCouldAssignTheWrongMonth()
    {
        var validator = new IngestionMovementInputValidator();
        var charge = CreateInput() with { OperationHint = IngestionOperationHint.CardCharge };

        Assert.Contains(validator.Validate(charge with { Direction = IngestionDirection.Credit }).Errors,
            error => error.ErrorCode == nameof(IngestionIssueCode.InvalidCardDetails));
        Assert.Contains(validator.Validate(charge with { Card = new(IngestionBillingStatus.Confirmed) }).Errors,
            error => error.ErrorCode == nameof(IngestionIssueCode.InvalidBillingDetails));
        Assert.Contains(validator.Validate(charge with
        {
            Card = new(IngestionBillingStatus.Forecast, ForecastBillingMonth: new DateOnly(2026, 11, 15))
        }).Errors, error => error.ErrorCode == nameof(IngestionIssueCode.InvalidBillingDetails));
        Assert.Contains(validator.Validate(charge with
        {
            Card = new(IngestionBillingStatus.Unknown, InstallmentNumber: 4, TotalInstallments: 3)
        }).Errors, error => error.ErrorCode == nameof(IngestionIssueCode.InvalidInstallments));
    }

    private static IngestionMovementInput CreateInput() =>
        new(Guid.NewGuid(), "conta-ficticia", "movimento-ficticio", new DateOnly(2026, 10, 29),
            "Despesa fictícia", IngestionDirection.Debit, 9999999999999999.99m, "BRL");
}
