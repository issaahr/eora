using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Entities.Ingestion;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Services.Interfaces;
using static HouseholdExpenseManager.Api.Services.ImportLedgerMovement;

namespace HouseholdExpenseManager.Api.Services;

internal sealed class BillPaymentReconciler(IImportStore store, IIngestionReferenceStore references)
{
    internal async Task<PayerReference?> PreparePayerReferenceAsync(
        IngestionMovementInput movement, Transaction proposed, CancellationToken cancellationToken)
    {
        if (movement.BillPayment is not { PayerDebit: { } debit } bill)
        {
            return null;
        }
        var payerMovement = movement with
        {
            ExternalAccountRef = bill.PayerExternalAccountRef,
            ExternalMovementRef = debit.ExternalMovementRef,
            MovementDate = debit.MovementDate,
            Direction = IngestionDirection.Debit,
            OperationHint = null,
            BillPayment = null
        };
        await references.RegisterMovementReferenceAsync(payerMovement.SourceRef, payerMovement.ExternalAccountRef,
            payerMovement.ExternalMovementRef, cancellationToken);
        return new(await store.GetReferenceAsync(payerMovement, cancellationToken),
            Fingerprint(CreateEntry(payerMovement, proposed.AccountId!.Value, store.WorkspaceId), null));
    }

    internal async Task<int?> ResolveAppliedDebitAsync(
        Transaction proposed, PayerReference payer, IReadOnlyList<Transaction> matches,
        CancellationToken cancellationToken)
    {
        var existing = payer.Reference.TransactionId is int id
            ? await store.FindTransactionAsync(id, cancellationToken)
            : null;
        if (existing is not null && payer.Reference.AppliedFingerprint == payer.Fingerprint)
        {
            if (existing.Type == TransactionType.Transfer && existing.AccountId == proposed.AccountId &&
                existing.DestinationAccountId == proposed.DestinationAccountId &&
                existing.Amount == proposed.Amount && existing.TransactionDate == proposed.TransactionDate)
            {
                return existing.Id;
            }
            if (matches.Count == 0 && Fingerprint(existing, null) == payer.Fingerprint)
            {
                existing.Type = TransactionType.Transfer;
                existing.DestinationAccountId = proposed.DestinationAccountId;
                return existing.Id;
            }
        }
        return null;
    }

    internal async Task<Transaction?> ProposeAsync(IngestionMovementInput movement, int accountId, CancellationToken cancellationToken)
    {
        var transaction = CreateEntry(movement, accountId, store.WorkspaceId);
        if (movement.OperationHint != IngestionOperationHint.CardBillPayment)
        {
            return transaction;
        }

        if (movement.BillPayment is not { } bill ||
            await references.ResolveAccountAsync(movement.SourceRef, movement.ExternalAccountRef, cancellationToken)
                is not { Kind: IngestionAccountKind.CreditCard } ||
            await references.ResolveAccountAsync(movement.SourceRef, bill.PayerExternalAccountRef, cancellationToken)
                is not { Kind: IngestionAccountKind.BankAccount } payer ||
            payer.AccountId == accountId ||
            !await store.HasBillCoverageAsync(movement, accountId, bill, cancellationToken))
        {
            return null;
        }
        transaction.AccountId = payer.AccountId;
        transaction.DestinationAccountId = accountId;
        transaction.Type = TransactionType.Transfer;
        transaction.TransactionDate = bill.PayerDebit?.MovementDate ?? movement.MovementDate;
        return transaction;
    }

    internal sealed record PayerReference(IngestionMovementReference Reference, string Fingerprint);
}
