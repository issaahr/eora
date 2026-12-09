using System.Net;
using System.Net.Http.Json;
using Eora.Api.Data;
using Eora.Api.DTOs.Ingestion;
using Eora.Api.DTOs.Transaction.Response;
using Eora.Api.Entities.Ingestion;
using Eora.Api.Enums;
using Eora.Api.Services.Interfaces;
using Eora.Api.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Eora.Api.Tests;

public sealed partial class ImportReconciliationTests
{
    [PostgresFact]
    public async Task ReviewsBillingMonthFromHistoryAndImportsAndKeepsTheDecisionWhenTheProviderDisagrees()
    {
        await using var factory = CreateFactory();
        var (user, other) = await CreateUsersAsync(factory);
        Guid workspace = user.Workspace.Id;
        Guid source = await InWorkspaceAsync(factory, workspace, async services =>
        {
            var account = await services.GetRequiredService<IAccountService>().CreateAsync(
                new("Cartão fictício", IngestionAccountKind.CreditCard), default);
            var references = services.GetRequiredService<IIngestionReferenceStore>();
            Guid id = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
            await references.BindAccountAsync(id, "cartao", account.Id, IngestionAccountKind.CreditCard, default);
            return id;
        });
        var forecast = new IngestionMovementInput(source, "cartao", "estimativa", October.AddDays(12),
            "Compra fictícia com previsão", IngestionDirection.Debit, 81.24m, "BRL",
            OperationHint: IngestionOperationHint.CardCharge,
        Card: new(IngestionBillingStatus.Forecast, ForecastBillingMonth: November,
                ForecastEvidence: BillingForecastEvidence.StatementPostingDate, ForecastRuleVersion: 1));
        var unknown = forecast with
        {
            ExternalMovementRef = "pendente", Description = "Compra fictícia sem fatura", Amount = 26.37m,
            Card = new(IngestionBillingStatus.Unknown)
        };
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var otherClient = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(client, username: user.Username);
        using var otherLogin = await TestSession.LoginAsync(otherClient, username: other.Username);

        Guid batch = await RecordAsync(factory, workspace, forecast, unknown);
        var items = (await RetryAsync(client, batch)).Items;
        Assert.Equal(ImportItemStatus.Provisional, items[0].Status);
        Assert.NotNull(items[1].BillingMonthReview);
        Assert.Null(items[1].BillingMonthReview!.Month);

        async Task<MonthlyHistoryResponse> HistoryAsync(DateOnly month) =>
            (await client.GetFromJsonAsync<MonthlyHistoryResponse>($"/api/transaction/history/paged?month={month:yyyy-MM-dd}"))!;

        var initial = await HistoryAsync(November);
        var provisional = Assert.Single(initial.Items);
        Assert.True(provisional.IsBillingPending);
        Assert.Equal(November, provisional.BillingForecastMonth);
        Assert.Equal("0.00", initial.ExpenseDecimal);
        using var beyondForecast = await EditImportedAsync(client, provisional.Id, provisional.Version,
            new("Compra fictícia", November.AddMonths(1), 81.24m));
        Assert.Equal(HttpStatusCode.BadRequest, beyondForecast.StatusCode);
        string historyPath = $"/api/transaction/{provisional.Id}/billing-month";
        DateOnly selected = November.AddMonths(1);
        var decision = new ReviewCardMonthRequest(selected, provisional.Version);
        using var forbidden = await PostAsync(otherClient, historyPath, decision);
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
        using var applied = await PostAsync(client, historyPath, decision);
        Assert.Equal(HttpStatusCode.NoContent, applied.StatusCode);
        var reviewedBatch = (await client.GetFromJsonAsync<ImportBatchDetail>($"/api/imports/{batch}"))!;
        Assert.Equal(ImportItemStatus.AlreadyImported, reviewedBatch.Items[0].Status);
        Assert.Equal(selected, reviewedBatch.Items[0].BillingMonthReview?.Month);
        using var repeated = await PostAsync(client, historyPath, decision);
        Assert.Equal(HttpStatusCode.NoContent, repeated.StatusCode);
        using var stale = await PostAsync(client, historyPath, decision with { Month = selected.AddMonths(1) });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        DateOnly pendingMonth = selected.AddMonths(1);
        using var pending = await PostAsync(client, $"/api/imports/{batch}/items/{items[1].Number}/billing-month",
            new ReviewCardMonthRequest(pendingMonth));
        pending.EnsureSuccessStatusCode();
        var imported = (await pending.Content.ReadFromJsonAsync<ImportBatchDetail>())!.Items[1];
        Assert.Equal(ImportItemStatus.Imported, imported.Status);
        Assert.Equal(pendingMonth, imported.BillingMonthReview?.Month);
        var january = await HistoryAsync(pendingMonth);
        Assert.Equal("26.37", january.ExpenseDecimal);
        Assert.Null(Assert.Single(january.Items).BillingDueDate);

        Guid fromProvider = await RecordAsync(factory, workspace, forecast with
        {
            Card = new(IngestionBillingStatus.Confirmed, BillingDueDate: November.AddDays(8))
        });
        var conflict = Assert.Single((await RetryAsync(client, fromProvider)).Items);
        Assert.Equal(ImportItemReason.SourceMovementChanged, conflict.Reason);
        Assert.Equal(provisional.Id, conflict.TransactionId);
        Assert.Equal(selected, conflict.SourceChange?.Current.ReviewedBillingMonth);
        var december = await HistoryAsync(selected);
        Assert.Equal("81.24", december.ExpenseDecimal);
        var corrected = Assert.Single(december.Items);
        Assert.Equal(provisional.Id, corrected.Id);
        Assert.Equal(provisional.TransactionDate, corrected.TransactionDate);
        Assert.Equal(selected, corrected.ReviewedBillingMonth);
        Assert.Null(corrected.BillingDueDate);
        Assert.Equal("0.00", (await HistoryAsync(November)).ExpenseDecimal);
        var insights = (await client.GetFromJsonAsync<MonthlyInsightsResponse>(
            $"/api/transaction/history/insights?month={selected:yyyy-MM-dd}"))!;
        Assert.Equal(december.ExpenseDecimal, insights.ExpenseDecimal);

        var records = await InWorkspaceAsync(factory, workspace, services => services.GetRequiredService<AppDbContext>()
            .CardMonthDecisions.Where(record => record.WorkspaceId == workspace).OrderBy(record => record.Id).ToArrayAsync());
        Assert.Equal(2, records.Length);
        Assert.Equal(CardMonthDecisionKind.Corrected, records[0].Kind);
        Assert.Equal(November, records[0].SuggestedMonth);
        Assert.Equal(BillingForecastEvidence.StatementPostingDate, records[0].SuggestionEvidence);
        Assert.Equal(1, records[0].SuggestionRuleVersion);
        Assert.Equal(selected, records[0].SelectedMonth);
        Assert.Equal(CardMonthDecisionKind.Assigned, records[1].Kind);
        Assert.Equal(batch, records[1].BatchId);
        Assert.Equal(pendingMonth, records[1].SelectedMonth);

        DateOnly groupMonth = pendingMonth.AddMonths(1);
        var firstGroup = forecast with
        {
            ExternalMovementRef = "grupo-um", Description = "Compra fictícia do grupo A", Amount = 13m,
            Card = forecast.Card! with { ForecastBillingMonth = groupMonth }
        };
        var secondGroup = firstGroup with
        {
            ExternalMovementRef = "grupo-dois", Description = "Compra fictícia do grupo B", Amount = 17m
        };
        Guid group = await RecordAsync(factory, workspace, firstGroup, secondGroup);
        var provisionalGroup = (await RetryAsync(client, group)).Items;
        string groupPath = $"/api/imports/{group}/billing-month";
        var versions = provisionalGroup.Select(item => new ReviewCardMonthSelection(item.Number, item.BillingMonthReview!.Version)).ToArray();
        using var invalidGroup = await PostAsync(client, groupPath,
            new ReviewCardMonthBatchRequest(groupMonth, [versions[0], versions[1] with { Version = null }]));
        Assert.Equal(HttpStatusCode.Conflict, invalidGroup.StatusCode);
        Assert.Equal("0.00", (await HistoryAsync(groupMonth)).ExpenseDecimal);
        using var groupApplied = await PostAsync(client, groupPath, new ReviewCardMonthBatchRequest(groupMonth, versions));
        groupApplied.EnsureSuccessStatusCode();
        Assert.Equal("30.00", (await HistoryAsync(groupMonth)).ExpenseDecimal);

        var sourceChange = Assert.IsType<ImportSourceChange>(conflict.SourceChange);
        using var acceptProvider = await PostAsync(client, $"/api/imports/{fromProvider}/items/{conflict.Number}/source-change",
            new ResolveImportSourceChangeRequest(true, sourceChange.Version));
        acceptProvider.EnsureSuccessStatusCode();
        var reconciled = await HistoryAsync(November);
        Assert.Equal("81.24", reconciled.ExpenseDecimal);
        Assert.Equal(provisional.Id, Assert.Single(reconciled.Items).Id);
        Assert.Equal("0.00", (await HistoryAsync(selected)).ExpenseDecimal);
    }

    [PostgresFact]
    public async Task ReviewsFinancialChangesToAForecastAndRejectsBatchConfirmationForItsOldMonth()
    {
        await using var factory = CreateFactory();
        var (user, _) = await CreateUsersAsync(factory);
        Guid workspace = user.Workspace.Id;
        Guid source = await InWorkspaceAsync(factory, workspace, async services =>
        {
            var account = await services.GetRequiredService<IAccountService>().CreateAsync(
                new("Cartão fictício", IngestionAccountKind.CreditCard), default);
            var references = services.GetRequiredService<IIngestionReferenceStore>();
            var id = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
            await references.BindAccountAsync(id, "cartao", account.Id, IngestionAccountKind.CreditCard, default);
            return id;
        });
        var first = new IngestionMovementInput(source, "cartao", "compra-um", October.AddDays(14),
            "Compra fictícia A", IngestionDirection.Debit, 20m, "BRL",
            OperationHint: IngestionOperationHint.CardCharge,
            Card: new(IngestionBillingStatus.Forecast, ForecastBillingMonth: November));
        var second = first with { ExternalMovementRef = "compra-dois", Description = "Compra fictícia B", Amount = 11m };
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(client, username: user.Username);
        Guid initialBatch = await RecordAsync(factory, workspace, first, second);
        var initialItems = (await RetryAsync(client, initialBatch)).Items;
        Assert.All(initialItems, item => Assert.Equal(ImportItemStatus.Provisional, item.Status));

        DateOnly newMonth = November.AddMonths(1);
        var observation = first with
        {
            Amount = 25m,
            Card = first.Card! with { ForecastBillingMonth = newMonth }
        };
        Guid newBatch = await RecordAsync(factory, workspace, observation);
        var changed = Assert.Single((await RetryAsync(client, newBatch)).Items);
        Assert.Equal(ImportItemReason.SourceMovementChanged, changed.Reason);
        var proposal = Assert.IsType<ImportSourceChange>(changed.SourceChange);
        Assert.Equal(November, proposal.Current.BillingForecastMonth);
        Assert.Equal("20.00", proposal.Current.AmountDecimal);
        Assert.Equal(newMonth, proposal.Proposed.BillingForecastMonth);
        Assert.Equal("25.00", proposal.Proposed.AmountDecimal);

        using var dismissed = await PostAsync(client, $"/api/imports/{newBatch}/items/{changed.Number}/source-change",
            new ResolveImportSourceChangeRequest(false, proposal.Version));
        dismissed.EnsureSuccessStatusCode();
        Guid repeatedBatch = await RecordAsync(factory, workspace, observation);
        var repeated = Assert.Single((await RetryAsync(client, repeatedBatch)).Items);
        Assert.Equal(ImportItemStatus.Provisional, repeated.Status);
        Assert.Equal(November, repeated.BillingMonthReview?.Month);

        newBatch = await RecordAsync(factory, workspace, observation with { Amount = 27m });
        changed = Assert.Single((await RetryAsync(client, newBatch)).Items);
        proposal = Assert.IsType<ImportSourceChange>(changed.SourceChange);
        using var applied = await PostAsync(client, $"/api/imports/{newBatch}/items/{changed.Number}/source-change",
            new ResolveImportSourceChangeRequest(true, proposal.Version));
        applied.EnsureSuccessStatusCode();
        Assert.Equal(ImportItemStatus.Provisional,
            Assert.Single((await applied.Content.ReadFromJsonAsync<ImportBatchDetail>())!.Items).Status);

        var updated = (await client.GetFromJsonAsync<ImportBatchDetail>($"/api/imports/{initialBatch}"))!;
        var selections = updated.Items.Select(item => new ReviewCardMonthSelection(item.Number, item.BillingMonthReview!.Version))
            .Reverse().ToArray();
        using var stale = await PostAsync(client, $"/api/imports/{initialBatch}/billing-month",
            new ReviewCardMonthBatchRequest(November, selections));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        foreach (DateOnly month in new[] { November, newMonth })
        {
            var history = (await client.GetFromJsonAsync<MonthlyHistoryResponse>(
                $"/api/transaction/history/paged?month={month:yyyy-MM-dd}"))!;
            Assert.Single(history.Items);
            Assert.Equal("0.00", history.ExpenseDecimal);
        }
    }
}
