using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Entities.Ingestion;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;

namespace HouseholdExpenseManager.Api.Services;

internal sealed partial class ImportService
{
    /// <inheritdoc />
    public async Task<ImportBatchDetail> ReviewOperationAsync(Guid batchId, int number, ReviewCardOperationRequest request,
        CancellationToken cancellationToken)
    {
        await store.InTransactionAsync(async () =>
        {
            var item = await store.GetItemAsync(batchId, number, cancellationToken);
            var movement = ReadMovement(item);
            if (!OperationChoices(item, movement, ReadIssues(item)).Contains(request.Decision) ||
                await references.ResolveAccountAsync(movement.SourceRef, movement.ExternalAccountRef, cancellationToken)
                    is not { Kind: IngestionAccountKind.CreditCard })
                throw new ConflictException("Confira as opções atuais desta revisão.");
            var reference = await store.GetReferenceAsync(movement, cancellationToken);
            if (reference.AppliedFingerprint != null || reference.ReviewedOperation.HasValue || IsSuperseded(item, reference))
                throw new ConflictException("Uma leitura ou decisão mais recente substituiu esta revisão.");
            reference.ReviewedOperation = request.Decision;
            reference.OperationReviewedAt = clock.GetUtcNow();
            await ApplyAsync(item, null, cancellationToken);
            await store.SaveAsync(cancellationToken);
        }, cancellationToken);
        return await GetAsync(batchId, cancellationToken);
    }

    private static CardOperationDecision[] OperationChoices(ImportBatchItem item, IngestionMovementInput movement,
        IngestionIssue[] issues)
    {
        if (item.Status != ImportItemStatus.NeedsReview || item.TransactionId.HasValue || movement.ReviewedOperation.HasValue) return [];
        if (issues is [{ Code: IngestionIssueCode.MissingCardDetails }])
            return Enum.GetValues<CardOperationDecision>();
        if (issues is [{ Code: IngestionIssueCode.CardAdjustmentNeedsReconciliation }])
            return movement.OperationHint switch
            {
                IngestionOperationHint.CardCashback => [CardOperationDecision.CreditCashback],
                IngestionOperationHint.CardReversal => [CardOperationDecision.RecordReversal],
                _ => [CardOperationDecision.CreditCashback, CardOperationDecision.RecordReversal, CardOperationDecision.RecordAdjustment]
            };
        return item.Reason == ImportItemReason.BillCoverageIncomplete && movement.Direction == IngestionDirection.Credit
            ? [CardOperationDecision.RecordBillPayment] : [];
    }

    private static IngestionMovementInput ApplyDecision(IngestionMovementInput input, CardOperationDecision decision) =>
        input with
        {
            ReviewedOperation = decision,
            OperationHint = decision switch
            {
                CardOperationDecision.Purchase => IngestionOperationHint.CardCharge,
                CardOperationDecision.CreditCashback => IngestionOperationHint.CardCashback,
                CardOperationDecision.RecordBillPayment => IngestionOperationHint.CardBillPayment,
                CardOperationDecision.RecordReversal => IngestionOperationHint.CardReversal,
                _ => IngestionOperationHint.CardAdjustment
            },
            Direction = decision == CardOperationDecision.Purchase ? IngestionDirection.Debit : IngestionDirection.Credit,
            Card = decision == CardOperationDecision.Purchase
                ? input.Card ?? input.StatementEvidence ?? new(IngestionBillingStatus.Unknown) : null
        };
}
