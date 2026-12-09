using System.Net;
using System.Net.Http.Json;
using Eora.Api.DTOs.Ingestion;
using Eora.Api.DTOs.Transaction.Response;
using Eora.Api.Enums;
using Eora.Api.Services.Interfaces;
using Eora.Api.Tests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Eora.Api.Tests;

public sealed partial class ImportReconciliationTests
{
    [PostgresFact]
    public async Task SupersededUnlinkedDuplicateRejectsBothDecisionsAndPreservesTotals()
    {
        using var factory = CreateFactory();
        var (owner, _) = await CreateUsersAsync(factory);
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(client, username: owner.Username);
        var workspace = owner.Workspace.Id;
        var (movement, firstCandidate) = await InWorkspaceAsync(factory, workspace, async services =>
        {
            var account = await services.GetRequiredService<IAccountService>().CreateAsync(new("Conta de teste"), default);
            var ledger = services.GetRequiredService<ITransactionService>();
            var first = await ledger.CreateManualExpenseAsync(new(account.Id, "Primeira", 100m, October), default);
            await ledger.CreateManualExpenseAsync(new(account.Id, "Segunda", 120m, October), default);
            var refs = services.GetRequiredService<IIngestionReferenceStore>();
            var source = await refs.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
            await refs.BindAccountAsync(source, "conta", account.Id, IngestionAccountKind.BankAccount, default);
            return (new IngestionMovementInput(source, "conta", "compra", October, "Compra",
                IngestionDirection.Debit, 100m, "BRL"), first.Id);
        });

        Guid older = await RecordAsync(factory, workspace, movement);
        Assert.Equal(ImportItemStatus.PossibleDuplicate, Assert.Single((await RetryAsync(client, older)).Items).Status);
        Guid latest = await RecordAsync(factory, workspace, movement with { Amount = 120m });
        Assert.Equal(ImportItemStatus.PossibleDuplicate, Assert.Single((await RetryAsync(client, latest)).Items).Status);

        var oldDetail = (await client.GetFromJsonAsync<ImportBatchDetail>($"/api/imports/{older}"))!;
        var obsolete = Assert.Single(oldDetail.Items);
        Assert.Equal(latest, obsolete.CurrentReviewBatch);
        Assert.Empty(obsolete.Matches);
        Assert.Equal(0, oldDetail.Batch.AppliedCount);
        Assert.Equal(0, oldDetail.Batch.ReviewCount);
        foreach (var decision in new[] { new ResolveImportItemRequest(ImportReviewDecision.KeepSeparate, null),
                     new ResolveImportItemRequest(ImportReviewDecision.MatchExisting, firstCandidate) })
        {
            using var rejected = await PostAsync(client, $"/api/imports/{older}/items/1/resolve", decision);
            Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        }
        var before = await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01");
        Assert.Equal("220.00", before!.ExpenseDecimal);
        using var accepted = await PostAsync(client, $"/api/imports/{latest}/items/1/resolve",
            new ResolveImportItemRequest(ImportReviewDecision.KeepSeparate, null));
        accepted.EnsureSuccessStatusCode();
        await RetryAsync(client, older);
        await RetryAsync(client, latest);
        var after = await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01");
        Assert.Equal("340.00", after!.ExpenseDecimal);
        Assert.Equal(3, after.TotalCount);
    }
}
