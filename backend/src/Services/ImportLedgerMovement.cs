using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Eora.Api.DTOs.Ingestion;
using Eora.Api.Entities;
using Eora.Api.Enums;

namespace Eora.Api.Services;

internal static class ImportLedgerMovement
{
    internal static Transaction CreateEntry(IngestionMovementInput movement, int accountId, Guid workspaceId) => new()
    {
        WorkspaceId = workspaceId,
        AccountId = accountId,
        Description = movement.Description,
        Amount = movement.Amount,
        TransactionDate = movement.Card?.PurchaseDate ?? movement.MovementDate,
        BillingDueDate = movement.Card?.BillingDueDate,
        BillingForecastMonth = movement.Card?.ForecastBillingMonth,
        BillingForecastEvidence = movement.Card?.ForecastEvidence,
        BillingForecastRuleVersion = movement.Card?.ForecastRuleVersion,
        Type = movement.Direction == IngestionDirection.Debit ? TransactionType.Expense : TransactionType.Income
    };

    internal static string Fingerprint(Transaction transaction, DateOnly? paymentDueDate)
    {
        var fields = JsonSerializer.SerializeToUtf8Bytes(new
        {
            transaction.AccountId, transaction.DestinationAccountId, transaction.TransactionDate,
            transaction.BillingDueDate, paymentDueDate, transaction.Type, Amount = transaction.Amount.ToString("0.00", CultureInfo.InvariantCulture)
        });
        return Convert.ToHexString(SHA256.HashData(fields));
    }
}
