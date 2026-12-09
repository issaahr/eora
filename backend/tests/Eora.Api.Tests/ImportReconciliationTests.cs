using Eora.Api.Configuration;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Eora.Api.Adapters.Pluggy;
using Eora.Api.Data;
using Eora.Api.DTOs.CategoryLimit.Response;
using Eora.Api.DTOs.Ingestion;
using Eora.Api.DTOs.SavingsGoal;
using Eora.Api.DTOs.Transaction.Request;
using Eora.Api.DTOs.Transaction.Response;
using Eora.Api.Entities;
using Eora.Api.Entities.Ingestion;
using Eora.Api.Enums;
using Eora.Api.Security;
using Eora.Api.Services.Interfaces;
using Eora.Api.Tests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace Eora.Api.Tests;

public sealed partial class ImportReconciliationTests
{
    private static readonly DateOnly October = new(2026, 10, 1);
    private static readonly DateOnly November = new(2026, 11, 1);

    [PostgresFact]
    public Task ExcelSpreadsheetRejectsInactiveDateFormatsBeforePostingCardCharges() =>
        AssertOnlyValidBillingDatePostsAsync(SpreadsheetBillingDateFixture.Create("0;dd/mm/yyyy", "47000"), rejectedRows: 1);

    [PostgresFact]
    public Task ExcelSpreadsheetRejectsAllSixAmbiguousBuiltInBillingDateFormats() =>
        AssertOnlyValidBillingDatePostsAsync(SpreadsheetBillingDateFixture.CreateForBuiltInFormats(34, 35, 52, 53, 55, 56), rejectedRows: 6);

    private static async Task AssertOnlyValidBillingDatePostsAsync(byte[] file, int rejectedRows)
    {
        await using var factory = CreateFactory();
        var (user, _) = await CreateUsersAsync(factory);
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        var account = await InWorkspaceAsync(factory, user.Workspace.Id, services =>
            services.GetRequiredService<IAccountService>().CreateAsync(new("Cartão fictício"), default));
        using var login = await TestSession.LoginAsync(client, username: user.Username);
        string csrf = await TestSession.GetCsrfAsync(client);
        string mapping = SerializeSpreadsheetMapping(new(SpreadsheetMappingMode.SingleAccount,
            [new(null, account.Id, IngestionAccountKind.CreditCard)]));
        using var previewResponse = await SendSpreadsheetAsync(client, "preview", "fatura.xlsx", file, csrf, mapping);
        previewResponse.EnsureSuccessStatusCode();
        var preview = (await previewResponse.Content.ReadFromJsonAsync<SpreadsheetPreview>())!;
        Assert.Equal(1, preview.AcceptedCount);
        Assert.Equal(rejectedRows + 1, preview.Rows.Count);
        Assert.All(preview.Rows.Take(rejectedRows), row => Assert.Contains("vencimento_fatura", row.Errors.Keys));
        Assert.Empty(preview.Rows[^1].Errors);
        using var confirmation = await SendSpreadsheetAsync(client, "confirm", "fatura.xlsx", file, csrf, mapping, preview.PreviewToken);
        confirmation.EnsureSuccessStatusCode();
        var item = Assert.Single((await confirmation.Content.ReadFromJsonAsync<ImportBatchDetail>())!.Items);
        Assert.Equal("Compra com vencimento em texto", item.Description);
        Assert.Equal(ImportItemStatus.Imported, item.Status);

        var purchaseMonth = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01"))!;
        Assert.Empty(purchaseMonth.Items);
        Assert.Equal("0.00", purchaseMonth.ExpenseDecimal);
        var invalidMonth = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2028-09-01"))!;
        Assert.Empty(invalidMonth.Items);
        Assert.Equal("0.00", invalidMonth.ExpenseDecimal);
        var confirmedMonth = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-11-01"))!;
        Assert.Single(confirmedMonth.Items);
        Assert.Equal("8.40", confirmedMonth.ExpenseDecimal);
    }

    [PostgresFact]
    public async Task SpreadsheetBillPaymentsStayOutOfLedgerWhileCoverageIsUnconfirmed()
    {
        await using var factory = CreateFactory();
        var (user, _) = await CreateUsersAsync(factory);
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        var (bank, card) = await InWorkspaceAsync(factory, user.Workspace.Id, async services =>
        {
            var accounts = services.GetRequiredService<IAccountService>();
            return (await accounts.CreateAsync(new("Conta fictícia"), default),
                await accounts.CreateAsync(new("Cartão fictício"), default));
        });
        using var login = await TestSession.LoginAsync(client, username: user.Username);
        string csrf = await TestSession.GetCsrfAsync(client);
        string mapping = JsonSerializer.Serialize(new
        {
            mode = "AccountColumn", accounts = new[]
            {
                new { label = "Banco", accountId = bank.Id, kind = "BankAccount" },
                new { label = "Cartão", accountId = card.Id, kind = "CreditCard" }
            }
        });
        byte[] file = Encoding.UTF8.GetBytes("""
            data;valor;descricao;tipo;conta;operacao
            10/11/2026;50,25;Pagamento na conta;debito;Banco;pagamento_fatura
            10/11/2026;50,25;Pagamento no cartão;credito;Cartão;pagamento_fatura
            10/11/2026;50,25;Direção incorreta;debito;Cartão;pagamento_fatura
            """);
        using var previewResponse = await SendSpreadsheetAsync(client, "preview", "faturas.csv", file, csrf, mapping);
        previewResponse.EnsureSuccessStatusCode();
        var preview = (await previewResponse.Content.ReadFromJsonAsync<SpreadsheetPreview>())!;
        Assert.Equal(2, preview.AcceptedCount);
        Assert.All(preview.Rows.Take(2), row => Assert.Contains("Pagamento de fatura", row.Warning));
        Assert.Contains("operacao", preview.Rows[2].Errors.Keys);
        using var response = await SendSpreadsheetAsync(client, "confirm", "faturas.csv", file, csrf, mapping, preview.PreviewToken);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        var detail = JsonSerializer.Deserialize<ImportBatchDetail>(body, JsonSerializerOptions.Web)!;
        Assert.All(detail.Items, item =>
        {
            Assert.Equal(ImportItemStatus.NeedsReview, item.Status);
            Assert.Equal(ImportItemReason.BillCoverageIncomplete, item.Reason);
            Assert.False(item.CanConfirmBillingDate);
        });
        using var json = JsonDocument.Parse(body);
        Assert.All(json.RootElement.GetProperty("items").EnumerateArray(), item =>
        {
            Assert.Equal("BillCoverageIncomplete", item.GetProperty("reason").GetString());
            var issue = Assert.Single(item.GetProperty("issues").EnumerateArray());
            Assert.Equal("BillPaymentNeedsReconciliation", issue.GetProperty("code").GetString());
        });
        var history = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-11-01"))!;
        Assert.Empty(history.Items);
        Assert.Equal("0.00", history.ExpenseDecimal);
    }

    [PostgresFact]
    public async Task SpreadsheetPreviewAndConfirmationUseTheSameLedgerAndKeepBatchesIsolated()
    {
        await using var factory = CreateFactory();
        var (user, other) = await CreateUsersAsync(factory);
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var otherClient = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        int bankId = 0;
        int cardId = 0;
        int manualId = await InWorkspaceAsync(factory, user.Workspace.Id, async services =>
        {
            var accounts = services.GetRequiredService<IAccountService>();
            bankId = (await accounts.CreateAsync(new("Conta corrente fictícia"), default)).Id;
            cardId = (await accounts.CreateAsync(new("Cartão fictício"), default)).Id;
            var ledger = services.GetRequiredService<ITransactionService>();
            return (await ledger.CreateManualExpenseAsync(new(bankId, "Mercado fictício", 83.42m, October.AddDays(4)), default)).Id;
        });
        using var login = await TestSession.LoginAsync(client, username: user.Username);
        using var otherLogin = await TestSession.LoginAsync(otherClient, username: other.Username);
        string token = await TestSession.GetCsrfAsync(client);
        string otherToken = await TestSession.GetCsrfAsync(otherClient);
        string mapping = JsonSerializer.Serialize(new
        {
            mode = "AccountColumn",
            accounts = new[]
            {
                new { label = "Conta corrente", accountId = bankId, kind = "BankAccount" },
                new { label = "Cartão", accountId = cardId, kind = "CreditCard" }
            }
        });

        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "SpreadsheetSamples");
        string baseCsv = (await File.ReadAllTextAsync(Path.Combine(sampleDirectory, "modelo-importacao.csv"))).TrimEnd();
        byte[] csv = Encoding.UTF8.GetBytes(baseCsv + "\n31/11/2026;10,003;;transferencia;Conta corrente;");
        using var previewResponse = await SendSpreadsheetAsync(client, "preview", "movimentos.csv", csv, token, mapping);
        previewResponse.EnsureSuccessStatusCode();
        var preview = (await previewResponse.Content.ReadFromJsonAsync<SpreadsheetPreview>())!;
        Assert.Equal(4, preview.AcceptedCount);
        Assert.Equal("83.42", preview.Rows[0].AmountDecimal);
        Assert.NotNull(preview.Rows[3].Warning);
        var invalid = Assert.Single(preview.Rows, row => row.Errors.Count > 0);
        Assert.Equal(6, invalid.Number);
        Assert.Equal(new[] { "data", "descricao", "tipo", "valor" }, invalid.Errors.Keys.Order(StringComparer.Ordinal));
        Assert.Empty((await client.GetFromJsonAsync<ImportBatchPage>("/api/imports"))!.Items);
        var before = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01"))!;
        Assert.Equal(manualId, Assert.Single(before.Items).Id);

        using var changedFile = await SendSpreadsheetAsync(client, "confirm", "movimentos.csv", Encoding.UTF8.GetBytes(baseCsv),
            token, mapping, preview.PreviewToken);
        Assert.Equal(HttpStatusCode.Conflict, changedFile.StatusCode);
        using var foreignMapping = await SendSpreadsheetAsync(otherClient, "preview", "movimentos.csv", csv, otherToken, mapping);
        Assert.Equal(HttpStatusCode.BadRequest, foreignMapping.StatusCode);

        var confirmations = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            using var response = await SendSpreadsheetAsync(client, "confirm", "movimentos.csv", csv, token, mapping, preview.PreviewToken);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<ImportBatchDetail>())!;
        }));
        var csvBatch = confirmations[0];
        Assert.Equal(csvBatch.Batch.Id, confirmations[1].Batch.Id);
        Assert.Single((await client.GetFromJsonAsync<ImportBatchPage>("/api/imports"))!.Items);
        Assert.Equal(4, csvBatch.Items.Count);
        Assert.Equal(ImportItemStatus.PossibleDuplicate, csvBatch.Items[0].Status);
        Assert.Equal(manualId, Assert.Single(csvBatch.Items[0].Matches).Id);
        Assert.Equal(ImportItemStatus.NeedsReview, csvBatch.Items[3].Status);
        Assert.Null(csvBatch.Items[3].TransactionId);
        using var batchOfOtherSpace = await otherClient.GetAsync($"/api/imports/{csvBatch.Batch.Id}");
        Assert.Equal(HttpStatusCode.NotFound, batchOfOtherSpace.StatusCode);
        Assert.Empty((await otherClient.GetFromJsonAsync<ImportBatchPage>("/api/imports"))!.Items);

        byte[] xlsx = await File.ReadAllBytesAsync(Path.Combine(sampleDirectory, "modelo-importacao.xlsx"));
        using var inspection = await SendSpreadsheetAsync(client, "inspect", "movimentos.xlsx", xlsx, token);
        inspection.EnsureSuccessStatusCode();
        Assert.Equal("Movimentos", (await inspection.Content.ReadFromJsonAsync<SpreadsheetInspection>())!.Sheet);
        using var excelPreviewResponse = await SendSpreadsheetAsync(client, "preview", "movimentos.xlsx", xlsx, token, mapping, sheet: "Movimentos");
        excelPreviewResponse.EnsureSuccessStatusCode();
        var excelPreview = (await excelPreviewResponse.Content.ReadFromJsonAsync<SpreadsheetPreview>())!;
        Assert.Equal(4, excelPreview.AcceptedCount);
        using var excelConfirmation = await SendSpreadsheetAsync(client, "confirm", "movimentos.xlsx", xlsx,
            token, mapping, excelPreview.PreviewToken, "Movimentos");
        excelConfirmation.EnsureSuccessStatusCode();
        var excelBatch = (await excelConfirmation.Content.ReadFromJsonAsync<ImportBatchDetail>())!;
        Assert.NotEqual(csvBatch.Batch.Id, excelBatch.Batch.Id);
        Assert.Equal(ImportItemStatus.PossibleDuplicate, excelBatch.Items[1].Status);
        Assert.Equal(csvBatch.Items[1].TransactionId, Assert.Single(excelBatch.Items[1].Matches).Id);

        var october = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01"))!;
        var november = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-11-01"))!;
        Assert.Equal(2, october.TotalCount);
        Assert.Equal("83.42", october.ExpenseDecimal);
        Assert.Equal("1800.00", october.IncomeDecimal);
        Assert.Equal("50.25", november.ExpenseDecimal);
        var charge = Assert.Single(november.Items);
        Assert.Equal(October.AddDays(28), charge.TransactionDate);
        Assert.Equal(November.AddDays(9), charge.BillingDueDate);

        string bankMappingForCard = JsonSerializer.Serialize(new
        {
            mode = "SingleAccount", accounts = new[] { new { accountId = cardId, kind = "BankAccount" } }
        });
        using var incompatible = await SendSpreadsheetAsync(client, "preview", "movimentos.csv", csv, token, bankMappingForCard);
        Assert.Equal(HttpStatusCode.Conflict, incompatible.StatusCode);

        var pending = csvBatch.Items[3];
        Assert.True(pending.CanConfirmBillingDate);
        string billingPath = $"/api/imports/{csvBatch.Batch.Id}/items/{pending.Number}/billing-date";
        DateOnly due = new(2026, 12, 10);
        using var foreignDate = await PostAsync(otherClient, billingPath, new ConfirmImportBillingDateRequest(due));
        Assert.Equal(HttpStatusCode.NotFound, foreignDate.StatusCode);
        using var invalidDate = await PostAsync(client, billingPath, new ConfirmImportBillingDateRequest(October));
        Assert.Equal(HttpStatusCode.BadRequest, invalidDate.StatusCode);
        using var confirmedDate = await PostAsync(client, billingPath, new ConfirmImportBillingDateRequest(due));
        confirmedDate.EnsureSuccessStatusCode();
        var confirmedItem = (await confirmedDate.Content.ReadFromJsonAsync<ImportBatchDetail>())!.Items[3];
        Assert.Equal(ImportItemStatus.Imported, confirmedItem.Status);
        Assert.False(confirmedItem.CanConfirmBillingDate);
        using var repeatedDate = await PostAsync(client, billingPath, new ConfirmImportBillingDateRequest(due));
        repeatedDate.EnsureSuccessStatusCode();
        Assert.Equal(confirmedItem.TransactionId, (await repeatedDate.Content.ReadFromJsonAsync<ImportBatchDetail>())!.Items[3].TransactionId);
        using var duplicateDate = await PostAsync(client, $"/api/imports/{excelBatch.Batch.Id}/items/{pending.Number}/billing-date",
            new ConfirmImportBillingDateRequest(due));
        duplicateDate.EnsureSuccessStatusCode();
        var duplicateItem = (await duplicateDate.Content.ReadFromJsonAsync<ImportBatchDetail>())!.Items[3];
        Assert.Equal(ImportItemStatus.PossibleDuplicate, duplicateItem.Status);
        Assert.Equal(confirmedItem.TransactionId, Assert.Single(duplicateItem.Matches).Id);
        var december = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-12-01"))!;
        Assert.Equal("12.34", december.ExpenseDecimal);
        Assert.Equal(due, Assert.Single(december.Items).BillingDueDate);
        var edit = new ImportedEntryEditRequest("Compra revisada", charge.TransactionDate.AddDays(-1), 48.19m);
        using var foreignEdit = await EditImportedAsync(otherClient, charge.Id, charge.Version, edit);
        Assert.Equal(HttpStatusCode.NotFound, foreignEdit.StatusCode);
        using var appliedEdit = await EditImportedAsync(client, charge.Id, charge.Version, edit);
        appliedEdit.EnsureSuccessStatusCode();
        using var staleEdit = await EditImportedAsync(client, charge.Id, charge.Version, edit);
        Assert.Equal(HttpStatusCode.Conflict, staleEdit.StatusCode);
        using var replayAfterBilling = await SendSpreadsheetAsync(client, "confirm", "movimentos.csv", csv, token, mapping, preview.PreviewToken);
        replayAfterBilling.EnsureSuccessStatusCode();
        var repeated = (await replayAfterBilling.Content.ReadFromJsonAsync<ImportBatchDetail>())!;
        Assert.Equal(csvBatch.Batch.Id, repeated.Batch.Id);
        Assert.Equal(confirmedItem.TransactionId, repeated.Items[3].TransactionId);
        var editedMonth = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-11-01"))!;
        var editedCharge = Assert.Single(editedMonth.Items);
        Assert.Equal((charge.Id, edit.Description, edit.TransactionDate, "48.19"),
            (editedCharge.Id, editedCharge.Description, editedCharge.TransactionDate, editedMonth.ExpenseDecimal));

        byte[] modifiedCsv = Encoding.UTF8.GetBytes(baseCsv.Replace("83,42", "82,90"));
        using var modifiedPreview = await SendSpreadsheetAsync(client, "preview", "movimentos.csv", modifiedCsv, token, mapping);
        var newPreview = (await modifiedPreview.Content.ReadFromJsonAsync<SpreadsheetPreview>())!;
        using var modifiedConfirm = await SendSpreadsheetAsync(client, "confirm", "movimentos.csv", modifiedCsv, token, mapping, newPreview.PreviewToken);
        modifiedConfirm.EnsureSuccessStatusCode();
        var newBatch = (await modifiedConfirm.Content.ReadFromJsonAsync<ImportBatchDetail>())!;
        Assert.NotEqual(csvBatch.Batch.Id, newBatch.Batch.Id);
        Assert.Contains(newBatch.Items, row => row.Status == ImportItemStatus.PossibleDuplicate);
        Assert.Contains(newBatch.Items, row => row.AmountDecimal == "82.90" && row.Status == ImportItemStatus.Imported);
    }

    [PostgresFact]
    public async Task ConcurrentSpreadsheetConfirmationsCannotAssignOppositeKindsToAnAccount()
    {
        await using var factory = CreateFactory();
        var (user, _) = await CreateUsersAsync(factory);
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        var account = await InWorkspaceAsync(factory, user.Workspace.Id, services =>
            services.GetRequiredService<IAccountService>().CreateAsync(new("Conta fictícia"), default));
        using var login = await TestSession.LoginAsync(client, username: user.Username);
        string csrf = await TestSession.GetCsrfAsync(client);
        byte[] file = Encoding.UTF8.GetBytes("data;valor;descricao;tipo\n02/10/2026;4,50;Compra fictícia;debito");
        var mappings = new[] { "BankAccount", "CreditCard" }.Select(kind => JsonSerializer.Serialize(new
        {
            mode = "SingleAccount", accounts = new[] { new { accountId = account.Id, kind } }
        })).ToArray();
        string[] tokens = await Task.WhenAll(mappings.Select(async mapping =>
        {
            using var response = await SendSpreadsheetAsync(client, "preview", "conta.csv", file, csrf, mapping);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<SpreadsheetPreview>())!.PreviewToken!;
        }));
        var statuses = await Task.WhenAll(mappings.Select(async (mapping, index) =>
        {
            using var response = await SendSpreadsheetAsync(client, "confirm", "conta.csv", file, csrf, mapping, tokens[index]);
            return response.StatusCode;
        }));
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, statuses.Order());
        Assert.Single((await client.GetFromJsonAsync<ImportBatchPage>("/api/imports"))!.Items);
    }

    [PostgresFact]
    public async Task SpreadsheetReplayRejectsLegacyPendingRowsOutsideTheCurrentPreview()
    {
        await using var factory = CreateFactory();
        var (user, _) = await CreateUsersAsync(factory);
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        byte[] file = Encoding.UTF8.GetBytes("""
            data;valor;descricao;tipo;operacao
            01/10/2026;1,00;Linha válida;debito;
            02/10/2026;2,00;Linha excluída;debito;transferencia
            """);
        var (batchId, mapping, key) = await InWorkspaceAsync(factory, user.Workspace.Id, async services =>
        {
            var account = await services.GetRequiredService<IAccountService>().CreateAsync(new("Conta fictícia"), default);
            var references = services.GetRequiredService<IIngestionReferenceStore>();
            Guid source = await references.CreateSourceAsync(IngestionSourceKind.SpreadsheetBatch, default);
            string accountRef = $"conta-{account.Id}";
            await references.BindAccountAsync(source, accountRef, account.Id, IngestionAccountKind.BankAccount, default);
            var movement = new IngestionMovementInput(source, accountRef, "linha-2", October, "Linha válida",
                IngestionDirection.Debit, 1.00m, "BRL");
            Guid batch = await services.GetRequiredService<IImportService>().RecordAsync(source,
                [movement, movement with { ExternalMovementRef = "linha-3", MovementDate = October.AddDays(1),
                    Amount = 2.00m, Description = "Linha excluída" }], default);
            var selected = new SpreadsheetMapping(SpreadsheetMappingMode.SingleAccount,
                [new(null, account.Id, IngestionAccountKind.BankAccount)]);
            return (batch, selected, await SetLegacySpreadsheetKeyAsync(services, user.Workspace.Id, batch, file, selected));
        });

        using var login = await TestSession.LoginAsync(client, username: user.Username);
        string csrf = await TestSession.GetCsrfAsync(client);
        string mappingJson = SerializeSpreadsheetMapping(mapping);
        using var previewResponse = await SendSpreadsheetAsync(client, "preview", "legacy.csv", file, csrf, mappingJson);
        previewResponse.EnsureSuccessStatusCode();
        var preview = (await previewResponse.Content.ReadFromJsonAsync<SpreadsheetPreview>())!;
        Assert.Equal(1, preview.AcceptedCount);
        Assert.Contains("operacao", preview.Rows[1].Errors.Keys);

        using var confirmation = await SendSpreadsheetAsync(client, "confirm", "legacy.csv", file, csrf, mappingJson, preview.PreviewToken);
        Assert.Equal(HttpStatusCode.Conflict, confirmation.StatusCode);
        var detail = (await client.GetFromJsonAsync<ImportBatchDetail>($"/api/imports/{batchId}"))!;
        Assert.All(detail.Items, item =>
        {
            Assert.Equal(ImportItemStatus.Pending, item.Status);
            Assert.Equal(0, item.Attempts);
        });
        var history = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01"))!;
        Assert.Empty(history.Items);
        byte[] persistedKey = await InWorkspaceAsync(factory, user.Workspace.Id, services => services.GetRequiredService<AppDbContext>().Database
            .SqlQuery<byte[]>($"""SELECT "SpreadsheetKey" AS "Value" FROM "ImportBatches" WHERE "WorkspaceId" = {user.Workspace.Id} AND "Id" = {batchId}""")
            .SingleAsync());
        Assert.Equal(key, persistedKey);
    }

    [PostgresFact]
    public async Task EquivalentMappingsReuseTheSameSpreadsheetBatchConcurrently()
    {
        await using var factory = CreateFactory();
        var (user, _) = await CreateUsersAsync(factory);
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        var (account, alternative) = await InWorkspaceAsync(factory, user.Workspace.Id, async services =>
        {
            var accounts = services.GetRequiredService<IAccountService>();
            return (await accounts.CreateAsync(new("Conta fictícia"), default),
                await accounts.CreateAsync(new("Outra conta fictícia"), default));
        });
        using var login = await TestSession.LoginAsync(client, username: user.Username);
        string csrf = await TestSession.GetCsrfAsync(client);
        byte[] file = Encoding.UTF8.GetBytes("data;valor;descricao;tipo;conta\n02/10/2026;4,50;Compra fictícia;debito;Origem");
        string Single(int id) => JsonSerializer.Serialize(new
        {
            mode = "SingleAccount", accounts = new[] { new { accountId = id, kind = "BankAccount" } }
        });
        string column = JsonSerializer.Serialize(new
        {
            mode = "AccountColumn", accounts = new[] { new { label = "Origem", accountId = account.Id, kind = "BankAccount" } }
        });

        async Task<Guid> ConfirmAsync(string mapping)
        {
            using var previewResponse = await SendSpreadsheetAsync(client, "preview", "conta.csv", file, csrf, mapping);
            previewResponse.EnsureSuccessStatusCode();
            var preview = (await previewResponse.Content.ReadFromJsonAsync<SpreadsheetPreview>())!;
            using var result = await SendSpreadsheetAsync(client, "confirm", "conta.csv", file, csrf, mapping, preview.PreviewToken);
            result.EnsureSuccessStatusCode();
            return (await result.Content.ReadFromJsonAsync<ImportBatchDetail>())!.Batch.Id;
        }

        Guid[] ids = await Task.WhenAll(ConfirmAsync(Single(account.Id)), ConfirmAsync(column));
        Assert.Equal(ids[0], ids[1]);
        await InWorkspaceAsync(factory, user.Workspace.Id, services => SetLegacySpreadsheetKeyAsync(services, user.Workspace.Id,
            ids[0], file, new(SpreadsheetMappingMode.SingleAccount, [new(null, account.Id, IngestionAccountKind.BankAccount)])));
        Assert.Equal(ids[0], await ConfirmAsync(Single(account.Id)));
        Assert.Equal(ids[0], await ConfirmAsync(column));
        Assert.NotEqual(ids[0], await ConfirmAsync(Single(alternative.Id)));
        var history = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01"))!;
        Assert.Equal(2, history.TotalCount);
        Assert.Equal("9.00", history.ExpenseDecimal);
    }

    [PostgresFact]
    public async Task FirstReplayOfPendingLegacyBatchesReusesEitherEquivalentMappingMode()
    {
        await using var factory = CreateFactory();
        var (user, _) = await CreateUsersAsync(factory);
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        Guid workspace = user.Workspace.Id;
        var (account, otherAccount) = await InWorkspaceAsync(factory, workspace, async services =>
        {
            var accounts = services.GetRequiredService<IAccountService>();
            return (await accounts.CreateAsync(new("Conta fictícia"), default),
                await accounts.CreateAsync(new("Outra conta fictícia"), default));
        });
        using var login = await TestSession.LoginAsync(client, username: user.Username);
        string csrf = await TestSession.GetCsrfAsync(client);
        var single = new SpreadsheetMapping(SpreadsheetMappingMode.SingleAccount,
            [new(null, account.Id, IngestionAccountKind.BankAccount)]);
        var column = new SpreadsheetMapping(SpreadsheetMappingMode.AccountColumn,
            [new("Origem", account.Id, IngestionAccountKind.BankAccount)]);

        async Task<Guid> ConfirmAsync(byte[] file, SpreadsheetMapping mapping)
        {
            string serialized = SerializeSpreadsheetMapping(mapping);
            using var previewResponse = await SendSpreadsheetAsync(client, "preview", "legacy.csv", file, csrf, serialized);
            previewResponse.EnsureSuccessStatusCode();
            var preview = (await previewResponse.Content.ReadFromJsonAsync<SpreadsheetPreview>())!;
            using var result = await SendSpreadsheetAsync(client, "confirm", "legacy.csv", file, csrf, serialized, preview.PreviewToken);
            result.EnsureSuccessStatusCode();
            var batch = (await result.Content.ReadFromJsonAsync<ImportBatchDetail>())!;
            Assert.Equal(ImportItemStatus.Imported, Assert.Single(batch.Items).Status);
            return batch.Batch.Id;
        }

        byte[] last = [];
        foreach (var (legacy, replay, day) in new[] { (single, column, 2), (column, single, 3) })
        {
            var date = new DateOnly(2026, 10, day);
            byte[] file = Encoding.UTF8.GetBytes($"data;valor;descricao;tipo;conta\n{day:D2}/10/2026;4,50;Compra fictícia;debito;Origem");
            Guid id = await InWorkspaceAsync(factory, workspace, async services =>
            {
                var references = services.GetRequiredService<IIngestionReferenceStore>();
                Guid source = await references.CreateSourceAsync(IngestionSourceKind.SpreadsheetBatch, default);
                string accountRef = $"conta-{account.Id}";
                await references.BindAccountAsync(source, accountRef, account.Id, IngestionAccountKind.BankAccount, default);
                Guid batch = await services.GetRequiredService<IImportService>().RecordAsync(source,
                    [new(source, accountRef, "linha-2", date, "Compra fictícia", IngestionDirection.Debit, 4.50m, "BRL")], default);
                await SetLegacySpreadsheetKeyAsync(services, workspace, batch, file, legacy);
                return batch;
            });
            var results = await Task.WhenAll(ConfirmAsync(file, replay), ConfirmAsync(file, replay));
            Assert.All(results, actual => Assert.Equal(id, actual));
            last = file;
        }

        Assert.Equal(2, (await client.GetFromJsonAsync<ImportBatchPage>("/api/imports"))!.Items.Count);
        var before = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01"))!;
        Assert.Equal(2, before.TotalCount);
        Assert.Equal("9.00", before.ExpenseDecimal);
        await ConfirmAsync(last, single with { Accounts = [new(null, otherAccount.Id, IngestionAccountKind.BankAccount)] });
        Assert.Equal(3, (await client.GetFromJsonAsync<ImportBatchPage>("/api/imports"))!.Items.Count);
    }

    [PostgresFact]
    public async Task CategorySuggestionsPreferSourceAndRequireConsistentManualChoicesInTheWorkspace()
    {
        await using var factory = CreateFactory();
        var (user, other) = await CreateUsersAsync(factory);
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(client, username: user.Username);

        await InWorkspaceAsync(factory, other.Workspace.Id, async services =>
        {
            var account = await services.GetRequiredService<IAccountService>().CreateAsync(new("Conta de outro espaço"), default);
            var category = await services.GetRequiredService<ICategoryService>().CreateAsync(new("Catálogo privado"), default);
            var ledger = services.GetRequiredService<ITransactionService>();
            var entry = await ledger.CreateManualExpenseAsync(new(account.Id, "Outro espaço", 4.25m, October), default);
            return await ledger.SetCategoryAsync(entry.Id, new(category.Id), default);
        });

        var (movement, marketId, shoppingId) = await InWorkspaceAsync(factory, user.Workspace.Id, async services =>
        {
            var account = await services.GetRequiredService<IAccountService>().CreateAsync(new("Conta fictícia"), default);
            var categories = services.GetRequiredService<ICategoryService>();
            var market = await categories.CreateAsync(new("Mercado"), default);
            var shopping = await categories.CreateAsync(new("Compras"), default);
            var ledger = services.GetRequiredService<ITransactionService>();
            foreach (var (description, categoryId) in new (string, int?)[]
            {
                ("Mercado fictício", market.Id), ("Mercado fictício", market.Id),
                ("Loja fictícia", market.Id), ("Loja fictícia", shopping.Id),
                ("Padaria fictícia", market.Id), ("Padaria fictícia", null)
            })
            {
                var entry = await ledger.CreateManualExpenseAsync(new(account.Id, description, 3.21m, October), default);
                await ledger.SetCategoryAsync(entry.Id, new(categoryId), default);
            }

            var references = services.GetRequiredService<IIngestionReferenceStore>();
            Guid source = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
            await references.BindAccountAsync(source, "conta-ficticia", account.Id, IngestionAccountKind.BankAccount, default);
            return (new IngestionMovementInput(source, "conta-ficticia", "origem", October.AddDays(4),
                "Mercado fictício", IngestionDirection.Debit, 83.42m, "BRL", SuggestedCategory: "  compras  "), market.Id, shopping.Id);
        });

        Guid batch = await RecordAsync(factory, user.Workspace.Id, movement,
            movement with { ExternalMovementRef = "descricao", Description = "  mercado FICTÍCIO  ", SuggestedCategory = "Indisponível" },
            movement with { ExternalMovementRef = "conflito", Description = "Loja fictícia", SuggestedCategory = null },
            movement with { ExternalMovementRef = "sem-categoria", Description = "Padaria fictícia", SuggestedCategory = null },
            movement with { ExternalMovementRef = "isolado", Description = "Outro espaço", SuggestedCategory = "Catálogo privado" });
        var imported = await RetryAsync(client, batch);
        Assert.All(imported.Items, item => Assert.Equal(ImportItemStatus.Imported, item.Status));
        var history = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01"))!;
        var entries = imported.Items.Select(item => history.Items.Single(entry => entry.Id == item.TransactionId)).ToArray();
        Assert.Equal(new int?[] { shoppingId, marketId, null, null, null }, entries.Select(entry => entry.CategoryId));
        Assert.All(entries, entry => Assert.False(entry.CategoryManuallySet));
    }

    [PostgresFact]
    public async Task ReplayAndProviderReplacementPreserveLedgerIdentityCategoryAndTotals()
    {
        await using var factory = CreateFactory();
        var (user, other) = await CreateUsersAsync(factory);
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var otherClient = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/imports")).StatusCode);
        using var login = await TestSession.LoginAsync(client, username: user.Username);
        using var otherLogin = await TestSession.LoginAsync(otherClient, username: other.Username);

        Guid workspace = user.Workspace.Id;
        var (first, replacement, correctedCategory) = await InWorkspaceAsync(factory, workspace, async services =>
        {
            var accounts = services.GetRequiredService<IAccountService>();
            var references = services.GetRequiredService<IIngestionReferenceStore>();
            var categories = services.GetRequiredService<ICategoryService>();
            var account = await accounts.CreateAsync(new("Conta fictícia"), default);
            var originallySuggested = await categories.CreateAsync(new("Compras"), default);
            var corrected = await categories.CreateAsync(new("Mercado"), default);
            await services.GetRequiredService<ICategoryLimitService>().CreateAsync(new(corrected.Id, 500), default);
            Guid originalId = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
            Guid replacementId = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
            await references.BindAccountAsync(originalId, "conta-a", account.Id, IngestionAccountKind.BankAccount, default);
            await references.BindAccountAsync(replacementId, "conta-b", account.Id, IngestionAccountKind.BankAccount, default);
            var movement = new IngestionMovementInput(originalId, "conta-a", "compra-a", October.AddDays(4),
                "Mercado fictício", IngestionDirection.Debit, 83.42m, "BRL", SuggestedCategory: originallySuggested.Name);
            return (movement, movement with
            {
                SourceRef = replacementId, ExternalAccountRef = "conta-b", ExternalMovementRef = "compra-b"
            }, corrected.Id);
        });
        Guid initial = await RecordAsync(factory, workspace, first);
        Guid concurrent = await RecordAsync(factory, workspace, first);
        var outcomes = await Task.WhenAll(RetryAsync(client, initial), RetryAsync(client, concurrent));
        int id = Assert.IsType<int>(Assert.Single(outcomes[0].Items).TransactionId);
        Assert.Equal(id, Assert.Single(outcomes[1].Items).TransactionId);
        Assert.Single(outcomes.SelectMany(outcome => outcome.Items), item => item.Status == ImportItemStatus.Imported);

        const string queue = "/api/transaction/history/paged?month=2026-10-01&pendingCategoryReview=true&pageSize=1";
        var suggested = Assert.Single((await client.GetFromJsonAsync<MonthlyHistoryResponse>(queue))!.Items);
        Assert.Equal(id, suggested.Id);
        Assert.Equal("Compras", suggested.CategoryName);
        Assert.Empty((await otherClient.GetFromJsonAsync<MonthlyHistoryResponse>(queue))!.Items);
        await AssertOctoberTotalsAsync(client, "83.42", "0.00");
        var correction = await ReviewCategoryAsync(client, suggested, correctedCategory);
        Assert.True(correction.CategoryManuallySet);
        Assert.Empty((await client.GetFromJsonAsync<MonthlyHistoryResponse>(queue))!.Items);

        Guid replay = await RecordAsync(factory, workspace, first with { SuggestedCategory = "Outra sugestão da origem" });
        Assert.Equal(id, Assert.Single((await RetryAsync(client, replay)).Items).TransactionId);

        Guid replacementBatch = await RecordAsync(factory, workspace, replacement,
            replacement with { ExternalMovementRef = "compra-nova", Description = "Outra compra fictícia", Amount = 12.01m, SuggestedCategory = null });
        string path = $"/api/imports/{replacementBatch}";
        Assert.Empty((await otherClient.GetFromJsonAsync<ImportBatchPage>("/api/imports"))!.Items);
        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.GetAsync(path)).StatusCode);
        var review = await RetryAsync(client, replacementBatch);
        Assert.Equal(ImportItemStatus.PossibleDuplicate, review.Items[0].Status);
        Assert.Equal(id, Assert.Single(review.Items[0].Matches).Id);
        Assert.Equal(ImportItemStatus.Imported, review.Items[1].Status);
        await AssertOctoberTotalsAsync(client, "95.43", "83.42");

        using var response = await PostAsync(client, $"{path}/items/1/resolve",
            new ResolveImportItemRequest(ImportReviewDecision.MatchExisting, id));
        response.EnsureSuccessStatusCode();
        var resolved = (await response.Content.ReadFromJsonAsync<ImportBatchDetail>())!;
        Assert.Equal(id, resolved.Items[0].TransactionId);
        Assert.Equal(ImportItemStatus.AlreadyImported, resolved.Items[0].Status);
        Assert.Equal(id, (await RetryAsync(client, replacementBatch)).Items[0].TransactionId);
        await AssertOctoberTotalsAsync(client, "95.43", "83.42");
        var history = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01"))!;
        Assert.Equal(2, history.TotalCount);
        Assert.Equal(correctedCategory, history.Items.Single(entry => entry.Id == id).CategoryId);
        Assert.True(history.Items.Single(entry => entry.Id == id).CategoryManuallySet);

        const string monthPath = "/api/transaction/history/paged?month=2026-10-01";
        var visible = history.Items.Single(entry => entry.Id == id);
        Assert.True(visible.IsImported);
        var bankEdit = new ImportedEntryEditRequest("Nome do titular", visible.TransactionDate.AddDays(1), visible.Amount);
        using var invalidBankAmount = await EditImportedAsync(client, id, visible.Version, bankEdit with { Amount = 1.23m });
        Assert.Equal(HttpStatusCode.Conflict, invalidBankAmount.StatusCode);
        using var bankSaved = await EditImportedAsync(client, id, visible.Version, bankEdit);
        bankSaved.EnsureSuccessStatusCode();
        var originalReading = await RecordAsync(factory, workspace, replacement);
        Assert.Equal(ImportItemStatus.AlreadyImported, Assert.Single((await RetryAsync(client, originalReading)).Items).Status);
        var renamedReading = await RecordAsync(factory, workspace, replacement with { Description = "  Descrição nova do banco  " });
        var conflict = Assert.IsType<ImportSourceChange>(Assert.Single((await RetryAsync(client, renamedReading)).Items).SourceChange);
        Assert.Equal(bankEdit.Description, conflict.Current.Description);
        Assert.Equal("Descrição nova do banco", conflict.Proposed.Description);
        Assert.Equal(bankEdit.TransactionDate, conflict.Proposed.Date);
        using var keep = await PostAsync(client, $"/api/imports/{renamedReading}/items/1/source-change",
            new ResolveImportSourceChangeRequest(false, conflict.Version));
        keep.EnsureSuccessStatusCode();
        replacement = replacement with { Description = "Descrição nova do banco" };
        visible = (await client.GetFromJsonAsync<MonthlyHistoryResponse>(monthPath))!.Items.Single(e => e.Id == id);
        Assert.Equal(bankEdit.TransactionDate, visible.TransactionDate);
        Assert.Equal(bankEdit.Description, visible.Description);
        using var foreignStrike = await SetStrickenAsync(otherClient, id, visible.Version, true);
        Assert.Equal(HttpStatusCode.NotFound, foreignStrike.StatusCode);
        using var struck = await SetStrickenAsync(client, id, visible.Version, true);
        Assert.Equal(HttpStatusCode.NoContent, struck.StatusCode);
        var hidden = Assert.Single((await client.GetFromJsonAsync<MonthlyHistoryResponse>(monthPath + "&stricken=true"))!.Items);
        Assert.True(hidden.IsStricken);
        Assert.Equal(bankEdit.Description, hidden.Description);
        Assert.Equal(bankEdit.TransactionDate, hidden.TransactionDate);
        Assert.Equal(id, hidden.Id);
        await AssertOctoberTotalsAsync(client, "12.01", "0.00");
        Guid struckReplay = await RecordAsync(factory, workspace, replacement with { Amount = 90.00m });
        Assert.Equal(ImportItemStatus.ReviewedOutsideLedger, Assert.Single((await RetryAsync(client, struckReplay)).Items).Status);
        var changedReference = replacement with { ExternalMovementRef = "novo-id-confirmado" };
        Guid ambiguous = await RecordAsync(factory, workspace, changedReference);
        var waiting = Assert.Single((await RetryAsync(client, ambiguous)).Items);
        Assert.Equal(ImportItemStatus.PossibleDuplicate, waiting.Status);
        Assert.True(Assert.Single(waiting.Matches).IsStricken);
        using var confirmHidden = await PostAsync(client, $"/api/imports/{ambiguous}/items/1/resolve",
            new ResolveImportItemRequest(ImportReviewDecision.MatchExisting, id));
        confirmHidden.EnsureSuccessStatusCode();
        Assert.Equal(id, Assert.Single((await confirmHidden.Content.ReadFromJsonAsync<ImportBatchDetail>())!.Items).TransactionId);
        await AssertOctoberTotalsAsync(client, "12.01", "0.00");
        using var staleRestore = await SetStrickenAsync(client, id, visible.Version, false);
        Assert.Equal(HttpStatusCode.Conflict, staleRestore.StatusCode);
        using var restore = await SetStrickenAsync(client, id, hidden.Version, false);
        Assert.Equal(HttpStatusCode.NoContent, restore.StatusCode);
        using var repeatRestore = await SetStrickenAsync(client, id, hidden.Version, false);
        Assert.Equal(HttpStatusCode.NoContent, repeatRestore.StatusCode);
        await AssertOctoberTotalsAsync(client, "95.43", "83.42");
        Assert.Equal(correctedCategory, (await client.GetFromJsonAsync<MonthlyHistoryResponse>(monthPath))!.Items.Single(e => e.Id == id).CategoryId);

        Guid changed = await RecordAsync(factory, workspace, replacement with { Amount = 90.00m });
        Assert.Equal(ImportItemReason.SourceMovementChanged, Assert.Single((await RetryAsync(client, changed)).Items).Reason);
        await AssertOctoberTotalsAsync(client, "95.43", "83.42");

        Guid spreadsheet = await InWorkspaceAsync(factory, workspace, async services =>
        {
            var references = services.GetRequiredService<IIngestionReferenceStore>();
            var bank = (await references.ResolveAccountAsync(first.SourceRef, first.ExternalAccountRef, default))!;
            Guid source = await references.CreateSourceAsync(IngestionSourceKind.SpreadsheetBatch, default);
            await references.BindAccountAsync(source, "csv", bank.AccountId, bank.Kind, default);
            return await services.GetRequiredService<IImportService>().RecordAsync(source,
                [first with { SourceRef = source, ExternalAccountRef = "csv", ExternalMovementRef = "linha-1" }], default);
        });
        Assert.Equal(ImportItemStatus.PossibleDuplicate, Assert.Single((await RetryAsync(client, spreadsheet)).Items).Status);
        using var separate = await PostAsync(client, $"/api/imports/{spreadsheet}/items/1/resolve",
            new ResolveImportItemRequest(ImportReviewDecision.KeepSeparate, null));
        separate.EnsureSuccessStatusCode();
        var distinct = Assert.Single((await separate.Content.ReadFromJsonAsync<ImportBatchDetail>())!.Items);
        Assert.Equal(ImportItemStatus.Imported, distinct.Status);
        Assert.NotEqual(id, distinct.TransactionId);
        Assert.Equal(distinct.TransactionId, Assert.Single((await RetryAsync(client, spreadsheet)).Items).TransactionId);
        await AssertOctoberTotalsAsync(client, "178.85", "83.42");

        var pending = (await client.GetFromJsonAsync<MonthlyHistoryResponse>(queue))!;
        Assert.Equal(2, pending.TotalCount);
        var uncategorized = Assert.Single((await client.GetFromJsonAsync<MonthlyHistoryResponse>(queue + "&uncategorized=true"))!.Items);
        Assert.Null(uncategorized.CategoryId);
        var cleared = await ReviewCategoryAsync(client, uncategorized, null);
        Assert.True(cleared.CategoryManuallySet);
        Assert.Null(cleared.CategoryId);
        Guid replayCleared = await RecordAsync(factory, workspace, replacement with
        {
            ExternalMovementRef = "compra-nova", Description = "Outra compra fictícia", Amount = 12.01m
        });
        Assert.Equal(uncategorized.Id, Assert.Single((await RetryAsync(client, replayCleared)).Items).TransactionId);

        Guid overlapping = await RecordAsync(factory, workspace, first with
        {
            ExternalMovementRef = "compra-sobreposta", Description = "Outra compra fictícia", Amount = 12.01m
        });
        var overlappingItem = Assert.Single((await RetryAsync(client, overlapping)).Items);
        Assert.Equal(ImportItemStatus.PossibleDuplicate, overlappingItem.Status);
        Assert.Equal(uncategorized.Id, Assert.Single(overlappingItem.Matches).Id);
        using var matchedCleared = await PostAsync(client, $"/api/imports/{overlapping}/items/1/resolve",
            new ResolveImportItemRequest(ImportReviewDecision.MatchExisting, uncategorized.Id));
        matchedCleared.EnsureSuccessStatusCode();
        var matchedItem = Assert.Single((await matchedCleared.Content.ReadFromJsonAsync<ImportBatchDetail>())!.Items);
        Assert.Equal(uncategorized.Id, matchedItem.TransactionId);

        var toConfirm = Assert.Single((await client.GetFromJsonAsync<MonthlyHistoryResponse>(queue))!.Items);
        Assert.Equal(distinct.TransactionId, toConfirm.Id);
        Assert.NotNull(toConfirm.CategoryId);
        Assert.Equal(toConfirm.CategoryId, (await ReviewCategoryAsync(client, toConfirm, toConfirm.CategoryId)).CategoryId);
        Assert.Empty((await client.GetFromJsonAsync<MonthlyHistoryResponse>(queue))!.Items);
        history = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01"))!;
        var stillUncategorized = Assert.Single(history.Items, entry => entry.Id == uncategorized.Id);
        Assert.True(stillUncategorized.CategoryManuallySet);
        Assert.Null(stillUncategorized.CategoryId);

        Guid changedIds = await RecordAsync(factory, workspace,
            first with { ExternalMovementRef = "compra-a-reidentificada" },
            first with { ExternalMovementRef = "outra-compra-igual" });
        var sameConnectionReview = await RetryAsync(client, changedIds);
        Assert.All(sameConnectionReview.Items, item =>
        {
            Assert.Equal(ImportItemStatus.PossibleDuplicate, item.Status);
            Assert.Contains(item.Matches, match => match.Id == id);
        });
        using var matchChangedId = await PostAsync(client, $"/api/imports/{changedIds}/items/1/resolve",
            new ResolveImportItemRequest(ImportReviewDecision.MatchExisting, id));
        matchChangedId.EnsureSuccessStatusCode();
        using var keepSeparate = await PostAsync(client, $"/api/imports/{changedIds}/items/2/resolve",
            new ResolveImportItemRequest(ImportReviewDecision.KeepSeparate, null));
        keepSeparate.EnsureSuccessStatusCode();
        var sameConnectionReplay = await RetryAsync(client, changedIds);
        Assert.Equal(id, sameConnectionReplay.Items[0].TransactionId);
        Assert.NotEqual(id, sameConnectionReplay.Items[1].TransactionId);
        await AssertOctoberTotalsAsync(client, "262.27", "83.42");

        await InWorkspaceAsync(factory, workspace, async services =>
        {
            var database = services.GetRequiredService<AppDbContext>();
            database.Transactions.Remove((await database.Transactions.FindAsync(id))!);
            return await database.SaveChangesAsync();
        });
        Guid deleted = await RecordAsync(factory, workspace, first);
        Assert.Equal(ImportItemReason.LedgerEntryRemoved, Assert.Single((await RetryAsync(client, deleted)).Items).Reason);
        await AssertOctoberTotalsAsync(client, "178.85", "0.00");
    }

    [PostgresFact]
    public async Task SourceChangeCanBeDismissedOrAppliedWithoutCreatingAnotherExpense()
    {
        using var factory = CreateFactory();
        var (owner, _) = await CreateUsersAsync(factory);
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(client, username: owner.Username);
        Guid workspace = owner.Workspace.Id;
        var original = await InWorkspaceAsync(factory, workspace, async services =>
        {
            var account = await services.GetRequiredService<IAccountService>().CreateAsync(new("Conta fictícia"), default);
            var references = services.GetRequiredService<IIngestionReferenceStore>();
            Guid source = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
            await references.BindAccountAsync(source, "banco", account.Id, IngestionAccountKind.BankAccount, default);
            return new IngestionMovementInput(source, "banco", "compra", October, "Compra fictícia",
                IngestionDirection.Debit, 18.22m, "BRL");
        });

        Guid seed = await RecordAsync(factory, workspace, original);
        int id = Assert.IsType<int>(Assert.Single((await RetryAsync(client, seed)).Items).TransactionId);
        var changed = original with { Amount = 21.53m };
        Guid reviewBatch = await RecordAsync(factory, workspace, changed);
        var change = Assert.Single((await RetryAsync(client, reviewBatch)).Items).SourceChange!;
        Assert.Equal("18.22", change.Current.AmountDecimal);
        Assert.Equal("21.53", change.Proposed.AmountDecimal);

        using var dismiss = await PostAsync(client, $"/api/imports/{reviewBatch}/items/1/source-change",
            new ResolveImportSourceChangeRequest(false, change.Version));
        dismiss.EnsureSuccessStatusCode();
        Guid replay = await RecordAsync(factory, workspace, changed);
        Assert.Equal(ImportItemStatus.AlreadyImported, Assert.Single((await RetryAsync(client, replay)).Items).Status);

        var dateOnly = changed with { MovementDate = October.AddDays(1) };
        Guid dateBatch = await RecordAsync(factory, workspace, dateOnly);
        var dateChange = Assert.Single((await RetryAsync(client, dateBatch)).Items).SourceChange!;
        Assert.Equal("18.22", dateChange.Proposed.AmountDecimal);
        using var acceptDate = await PostAsync(client, $"/api/imports/{dateBatch}/items/1/source-change",
            new ResolveImportSourceChangeRequest(true, dateChange.Version));
        acceptDate.EnsureSuccessStatusCode();
        var afterDate = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01"))!;
        Assert.Equal("18.22", afterDate.ExpenseDecimal);
        Assert.Equal(dateOnly.MovementDate, Assert.Single(afterDate.Items).TransactionDate);

        Guid olderVersion = await RecordAsync(factory, workspace, changed with { Amount = 28m });
        var older = Assert.IsType<ImportSourceChange>(Assert.Single((await RetryAsync(client, olderVersion)).Items).SourceChange);
        Guid newVersion = await RecordAsync(factory, workspace, changed with { Amount = 23.45m });
        var next = Assert.Single((await RetryAsync(client, newVersion)).Items).SourceChange!;
        Assert.Equal("18.22", next.Current.AmountDecimal);
        string oldPath = $"/api/imports/{olderVersion}/items/1/source-change";
        using var superseded = await PostAsync(client, oldPath, new ResolveImportSourceChangeRequest(true, older.Version));
        Assert.Equal(HttpStatusCode.Conflict, superseded.StatusCode);
        string path = $"/api/imports/{newVersion}/items/1/source-change";
        using var stale = await PostAsync(client, path, new ResolveImportSourceChangeRequest(true, next.Version + 1));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var accept = await PostAsync(client, path, new ResolveImportSourceChangeRequest(true, next.Version));
        accept.EnsureSuccessStatusCode();
        var olderDetail = (await client.GetFromJsonAsync<ImportBatchDetail>($"/api/imports/{olderVersion}"))!;
        var supersededItem = Assert.Single(olderDetail.Items);
        Assert.Null(supersededItem.SourceChange);
        Assert.Equal(ImportItemReason.SourceChangeSuperseded, supersededItem.Reason);

        var history = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01"))!;
        Assert.Equal("23.45", history.ExpenseDecimal);
        var entry = Assert.Single(history.Items);
        Assert.Equal(id, entry.Id);
        using var olderWithCurrentVersion = await PostAsync(client, oldPath, new ResolveImportSourceChangeRequest(true, entry.Version));
        Assert.Equal(HttpStatusCode.Conflict, olderWithCurrentVersion.StatusCode);
        var retriedOlder = Assert.Single((await RetryAsync(client, olderVersion)).Items);
        Assert.Equal(ImportItemReason.SourceChangeSuperseded, retriedOlder.Reason);
        Assert.Null(retriedOlder.SourceChange);
        var afterRetry = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01"))!;
        Assert.Equal("23.45", afterRetry.ExpenseDecimal);
    }

    [PostgresFact]
    public async Task DemoUsesRepeatableCyclesAndKeepsVisitorsIsolated()
    {
        using var factory = CreateFactory(demoEnabled: true);
        var (first, second) = await CreateUsersAsync(factory);
        using var firstClient = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var secondClient = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var firstLogin = await TestSession.LoginAsync(firstClient, username: first.Username);
        using var secondLogin = await TestSession.LoginAsync(secondClient, username: second.Username);

        async Task<ImportBatchDetail> RunAsync(HttpClient client, int cycle)
        {
            using var response = await PostAsync(client, $"/api/imports/demo/{cycle}", new { });
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<ImportBatchDetail>())!;
        }

        var initial = await RunAsync(firstClient, 1);
        Assert.Contains(initial.Items, item => item.Status == ImportItemStatus.Provisional);
        Assert.Contains(initial.Items, item => item.Reason == ImportItemReason.BillCoverageIncomplete);
        Assert.Equal(initial.Batch.Id, (await RunAsync(firstClient, 1)).Batch.Id);
        var update = await RunAsync(firstClient, 2);
        Assert.Contains(update.Items, item => item.Status == ImportItemStatus.PossibleDuplicate);
        Assert.Contains(update.Items, item => item.Reason == ImportItemReason.SourceMovementChanged);
        Assert.Contains(update.Items, item => item.Description == "Pagamento de fatura fictícia" &&
            item.Status == ImportItemStatus.Imported);
        using var forbidden = await secondClient.GetAsync($"/api/imports/{initial.Batch.Id}");
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
        Assert.NotEqual(initial.Batch.Id, (await RunAsync(secondClient, 1)).Batch.Id);

        var period = initial.Items[0].Date;
        var calendar = await firstClient.GetFromJsonAsync<int[]>($"/api/transaction/history/months?year={period.Year}");
        Assert.Contains(period.Month, calendar!);
        using var invalidYear = await firstClient.GetAsync("/api/transaction/history/months?year=0");
        Assert.Equal(HttpStatusCode.BadRequest, invalidYear.StatusCode);
        var (accountId, categoryId) = await InWorkspaceAsync(factory, first.Workspace.Id, async services =>
        {
            var account = await services.GetRequiredService<IAccountService>()
                .CreateAsync(new("Carteira de teste"), default);
            var category = await services.GetRequiredService<ICategoryService>().CreateAsync(new("Mercado"), default);
            await services.GetRequiredService<ICategoryLimitService>().CreateAsync(new(category.Id, 100m), default);
            return (account.Id, category.Id);
        });
        using var manual = await PostAsync(firstClient, "/api/transaction/manual-expense",
            new ManualTransactionRequest(accountId, "Despesa manual fictícia", 20m, period));
        manual.EnsureSuccessStatusCode();

        string mapping = JsonSerializer.Serialize(new
        {
            mode = "SingleAccount", accounts = new[] { new { accountId, kind = "BankAccount" } }
        });
        string csvDate = period.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
        byte[] csv = Encoding.UTF8.GetBytes($"data;valor;descricao;tipo\n{csvDate};12,00;Despesa CSV fictícia;debito");
        string csrf = await TestSession.GetCsrfAsync(firstClient);
        using var previewResponse = await SendSpreadsheetAsync(firstClient, "preview", "demo.csv", csv, csrf, mapping);
        previewResponse.EnsureSuccessStatusCode();
        var preview = (await previewResponse.Content.ReadFromJsonAsync<SpreadsheetPreview>())!;
        using var confirmed = await SendSpreadsheetAsync(firstClient, "confirm", "demo.csv", csv, csrf, mapping, preview.PreviewToken);
        confirmed.EnsureSuccessStatusCode();
        var month = period.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var history = (await firstClient.GetFromJsonAsync<MonthlyHistoryResponse>($"/api/transaction/history/paged?month={month}"))!;
        Assert.Equal("160.67", history.ExpenseDecimal);
        var demoExpense = Assert.Single(history.Items, item => item.Description == "Mercado fictício");
        await ReviewCategoryAsync(firstClient, demoExpense, categoryId);
        var insights = (await firstClient.GetFromJsonAsync<MonthlyInsightsResponse>($"/api/transaction/history/insights?month={month}"))!;
        var limits = (await firstClient.GetFromJsonAsync<CategoryLimitUsageResponse>($"/api/category-limits/usage?month={month}"))!;
        Assert.Equal(history.ExpenseDecimal, insights.ExpenseDecimal);
        Assert.Equal("83.42", Assert.Single(limits.Items).SpentDecimal);
    }

    [PostgresFact]
    public async Task PluggyResumesPagesAndResolvesWebhookScopeFromPersistedConnections()
    {
        string clientId = Guid.NewGuid().ToString("N");
        string webhookKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        using var fixture = new SandboxFixture();
        using var factory = CreateFactory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("BankConnections:Profile", "PluggySandbox");
            builder.UseSetting("Pluggy:ClientId", clientId);
            builder.UseSetting("Pluggy:ClientSecret", Guid.NewGuid().ToString("N"));
            builder.UseSetting("Pluggy:WebhookSecret", webhookKey);
            builder.UseSetting("Pluggy:SandboxConnectorId", "1");
            builder.ConfigureServices(services =>
            {
                services.Remove(services.Single(service => service.ServiceType == typeof(IHostedService) &&
                    service.ImplementationType == typeof(PluggySyncWorker)));
                services.AddScoped(provider => new PluggyClient(fixture.Client, provider.GetRequiredService<PluggyOptions>()));
            });
        });
        var (owner, other) = await CreateUsersAsync(factory);
        async Task BindAsync(EoraUser user, Guid itemId)
        {
            await InWorkspaceAsync(factory, user.Workspace.Id, async services =>
            {
                Guid source = await services.GetRequiredService<IIngestionReferenceStore>()
                    .CreateSourceAsync(IngestionSourceKind.BankConnection, default);
                var database = services.GetRequiredService<AppDbContext>();
                database.PluggyConnections.Add(new PluggyConnection
                {
                    ItemId = itemId, SourceId = source, WorkspaceId = user.Workspace.Id,
                    Profile = BankConnectionProfile.PluggySandbox, ConnectorId = 1, InstitutionKey = "connector:1",
                    NextAttemptAt = DateTimeOffset.UtcNow.AddMinutes(-1)
                });
                return await database.SaveChangesAsync();
            });
        }

        await BindAsync(owner, fixture.FirstItem);
        await BindAsync(other, fixture.SecondItem);
        var worker = new PluggySyncWorker(factory.Services.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System, NullLogger<PluggySyncWorker>.Instance);
        Assert.True(await worker.ProcessNextAsync(default));
        Assert.True(await worker.ProcessNextAsync(default));
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var otherClient = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(client, username: owner.Username);
        using var otherLogin = await TestSession.LoginAsync(otherClient, username: other.Username);
        Assert.Equal(BankConnectionStatus.Failed, Assert.Single((await client.GetFromJsonAsync<PluggySyncOverview[]>("/api/pluggy/status"))!).Status);
        Assert.Equal(BankConnectionStatus.Ready, Assert.Single((await otherClient.GetFromJsonAsync<PluggySyncOverview[]>("/api/pluggy/status"))!).Status);

        async Task<HttpStatusCode> SignalAsync(Guid itemId, Guid eventId, bool valid)
        {
            long stamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            string payload = JsonSerializer.Serialize(new { itemId, eventId, clientId, @event = "item/updated" });
            byte[] digest = HMACSHA256.HashData(Encoding.UTF8.GetBytes(webhookKey),
                Encoding.UTF8.GetBytes($"{stamp}.{payload}"));
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/pluggy/webhook")
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            request.Headers.Add("X-Pluggy-Signature", $"t={stamp},v1={Convert.ToHexString(valid ? digest : new byte[32])}");
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        }

        Guid eventId = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Unauthorized, await SignalAsync(fixture.FirstItem, eventId, false));
        Assert.Equal(HttpStatusCode.Accepted, await SignalAsync(Guid.NewGuid(), eventId, true));
        Assert.False(await worker.ProcessNextAsync(default));
        fixture.FailSecondPage = false;
        Assert.Equal(HttpStatusCode.Accepted, await SignalAsync(fixture.FirstItem, eventId, true));
        Assert.True(await worker.ProcessNextAsync(default));
        Assert.Equal(HttpStatusCode.Accepted, await SignalAsync(fixture.FirstItem, eventId, true));
        Assert.False(await worker.ProcessNextAsync(default));

        const string history = "/api/transaction/history/paged?month=2026-10-01";
        var ownerHistory = (await client.GetFromJsonAsync<MonthlyHistoryResponse>(history))!;
        var otherHistory = (await otherClient.GetFromJsonAsync<MonthlyHistoryResponse>(history))!;
        Assert.Equal("31.00", ownerHistory.ExpenseDecimal);
        Assert.Equal("23.00", otherHistory.ExpenseDecimal);
        Assert.Equal(2, ownerHistory.TotalCount);
        Assert.Equal(1, otherHistory.TotalCount);
        Assert.Equal(BankConnectionStatus.Ready, Assert.Single((await client.GetFromJsonAsync<PluggySyncOverview[]>("/api/pluggy/status"))!).Status);
        var initialBatches = (await client.GetFromJsonAsync<ImportBatchPage>("/api/imports"))!;
        Assert.Equal(2, initialBatches.Items.Count);

        async Task ApplyProviderAmountAsync(decimal amount, string expectedAmount)
        {
            fixture.FirstAmount = amount;
            Assert.Equal(HttpStatusCode.Accepted, await SignalAsync(fixture.FirstItem, Guid.NewGuid(), true));
            Assert.True(await worker.ProcessNextAsync(default));
            var batches = (await client.GetFromJsonAsync<ImportBatchPage>("/api/imports"))!;
            var batch = Assert.Single(batches.Items, entry => entry.ReviewCount == 1);
            var detail = (await client.GetFromJsonAsync<ImportBatchDetail>($"/api/imports/{batch.Id}"))!;
            var item = Assert.Single(detail.Items);
            var change = Assert.IsType<ImportSourceChange>(item.SourceChange);
            Assert.Equal(expectedAmount, change.Proposed.AmountDecimal);

            using var foreignRetry = await PostAsync(otherClient, $"/api/imports/{batch.Id}/retry", new { });
            Assert.Equal(HttpStatusCode.NotFound, foreignRetry.StatusCode);
            var afterForeignRetry = (await client.GetFromJsonAsync<ImportBatchDetail>($"/api/imports/{batch.Id}"))!;
            Assert.Equal(detail.Batch, afterForeignRetry.Batch);
            var preserved = Assert.Single(afterForeignRetry.Items);
            Assert.Equal((item.Status, item.Attempts, item.TransactionId, change),
                (preserved.Status, preserved.Attempts, preserved.TransactionId,
                    Assert.IsType<ImportSourceChange>(preserved.SourceChange)));

            using var response = await PostAsync(client, $"/api/imports/{batch.Id}/items/{item.Number}/source-change",
                new ResolveImportSourceChangeRequest(true, change.Version));
            response.EnsureSuccessStatusCode();
        }

        await ApplyProviderAmountAsync(120m, "120.00");
        await ApplyProviderAmountAsync(20m, "20.00");
        var reverted = (await client.GetFromJsonAsync<MonthlyHistoryResponse>(history))!;
        Assert.Equal("31.00", reverted.ExpenseDecimal);
        Assert.Equal(ownerHistory.Items.Select(item => item.Id), reverted.Items.Select(item => item.Id));

        var category = await InWorkspaceAsync(factory, owner.Workspace.Id, services =>
            services.GetRequiredService<ICategoryService>().CreateAsync(new("Mercado fictício"), default));
        await ReviewCategoryAsync(client, reverted.Items[0], category.Id);
        var classified = (await client.GetFromJsonAsync<MonthlyHistoryResponse>(history))!;
        using var goalResult = await PostAsync(client, "/api/savings-goals",
            new SavingsGoalRequest("Reserva fictícia", 500m, new(2099, 12, 1)), Guid.NewGuid());
        goalResult.EnsureSuccessStatusCode();
        var goal = (await goalResult.Content.ReadFromJsonAsync<SavingsGoalResponse>())!;
        string contributions = $"/api/savings-goals/{goal.Id}/contributions";
        using var saved = await SaveContributionAsync(client, $"{contributions}/{Guid.NewGuid()}", new(15m, null));
        saved.EnsureSuccessStatusCode();
        var contribution = Assert.Single((await client.GetFromJsonAsync<SavingsContributionResponse[]>(contributions))!);

        var pageRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releasePage = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.BeforeTransactionsAsync = async token =>
        {
            pageRequested.TrySetResult();
            await releasePage.Task.WaitAsync(token);
        };
        fixture.FirstAmount = 135m;
        var batchesBefore = (await client.GetFromJsonAsync<ImportBatchPage>("/api/imports"))!;
        Assert.Equal(HttpStatusCode.Accepted, await SignalAsync(fixture.FirstItem, Guid.NewGuid(), true));
        var reading = worker.ProcessNextAsync(default);
        try
        {
            await pageRequested.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var bank = Assert.Single((await client.GetFromJsonAsync<PluggySyncOverview[]>("/api/pluggy/status"))!);
            var route = $"/api/pluggy/connections/{bank.SourceId}/disconnect";
            using var foreign = await PostAsync(otherClient, route, new { });
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
            using var stopped = await PostAsync(client, route, new { });
            Assert.Equal(HttpStatusCode.NoContent, stopped.StatusCode);
        }
        finally { releasePage.TrySetResult(); }
        Assert.True(await reading);
        Assert.Equal(HttpStatusCode.Accepted, await SignalAsync(fixture.FirstItem, Guid.NewGuid(), true));
        Assert.False(await worker.ProcessNextAsync(default));
        Assert.Equal(BankConnectionStatus.Disconnected, Assert.Single((await client.GetFromJsonAsync<PluggySyncOverview[]>("/api/pluggy/status"))!).Status);
        var batchesAfter = (await client.GetFromJsonAsync<ImportBatchPage>("/api/imports"))!;
        Assert.Equal(batchesBefore.Items, batchesAfter.Items);
        var preservedHistory = (await client.GetFromJsonAsync<MonthlyHistoryResponse>(history))!;
        Assert.Equal(reverted.ExpenseDecimal, preservedHistory.ExpenseDecimal);
        Assert.Equal(classified.Items, preservedHistory.Items);
        Assert.Equal(contribution, Assert.Single((await client.GetFromJsonAsync<SavingsContributionResponse[]>(contributions))!));
    }

    [PostgresFact]
    public async Task PluggyCardSandboxProfilesKeepAdjustmentsOutOfExpensesAndConfirmOnlyTheirOwnBills()
    {
        using var sandbox = new CardSandboxFixture();
        await using var factory = CreateFactory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("BankConnections:Profile", "PluggySandbox");
            builder.UseSetting("Pluggy:ClientId", Guid.NewGuid().ToString("N"));
            builder.UseSetting("Pluggy:ClientSecret", Guid.NewGuid().ToString("N"));
            builder.UseSetting("Pluggy:WebhookSecret", Guid.NewGuid().ToString("N"));
            builder.UseSetting("Pluggy:SandboxConnectorId", sandbox.ConnectorId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.ConfigureServices(services =>
            {
                services.Remove(services.Single(service => service.ServiceType == typeof(IHostedService) &&
                    service.ImplementationType == typeof(PluggySyncWorker)));
                services.AddScoped(provider => new PluggyClient(sandbox.Client, provider.GetRequiredService<PluggyOptions>()));
            });
        });
        var (user, _) = await CreateUsersAsync(factory);
        await InWorkspaceAsync(factory, user.Workspace.Id, async services =>
        {
            var database = services.GetRequiredService<AppDbContext>();
            var references = services.GetRequiredService<IIngestionReferenceStore>();
            foreach (var itemId in new[] { sandbox.BasicItem, sandbox.OpenFinanceItem })
            {
                Guid source = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
                database.PluggyConnections.Add(new PluggyConnection
                {
                    ItemId = itemId, SourceId = source, WorkspaceId = user.Workspace.Id,
                    Profile = BankConnectionProfile.PluggySandbox, ConnectorId = sandbox.ConnectorId,
                    InstitutionKey = itemId == sandbox.BasicItem ? "sandbox:basic" : "sandbox:of",
                    NextAttemptAt = DateTimeOffset.UtcNow.AddMinutes(-1)
                });
            }
            return await database.SaveChangesAsync();
        });

        var worker = new PluggySyncWorker(factory.Services.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System, NullLogger<PluggySyncWorker>.Instance);
        Assert.True(await worker.ProcessNextAsync(default));
        Assert.True(await worker.ProcessNextAsync(default));
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(client, username: user.Username);

        async Task<ImportItemResult[]> ReadItemsAsync()
        {
            var batches = (await client.GetFromJsonAsync<ImportBatchPage>("/api/imports"))!;
            return (await Task.WhenAll(batches.Items.Select(batch =>
                client.GetFromJsonAsync<ImportBatchDetail>($"/api/imports/{batch.Id}"))))
                .SelectMany(batch => batch!.Items).ToArray();
        }

        var statuses = (await client.GetFromJsonAsync<PluggySyncOverview[]>("/api/pluggy/status"))!;
        Assert.Equal(2, statuses.Length);
        Assert.All(statuses, status => Assert.Equal(BankConnectionStatus.Ready, status.Status));
        var items = await ReadItemsAsync();
        Assert.All(items.Where(item => item.Description == "Crédito sintético de recompensa"), item =>
        {
            Assert.Equal(ImportItemStatus.NeedsReview, item.Status);
            Assert.Equal(IngestionIssueCode.CardAdjustmentNeedsReconciliation, Assert.Single(item.Issues).Code);
        });
        Assert.Equal(100, items.Count(item => item.Issues.Any(
            issue => issue.Code == IngestionIssueCode.CardAdjustmentNeedsReconciliation)));
        Assert.Equal(2, items.Count(item => item.Reason == ImportItemReason.BillCoverageIncomplete));
        Assert.Equal(19, items.Count(item => item.Issues.Any(issue => issue.Code == IngestionIssueCode.MissingCardDetails)));
        Assert.Equal(2, items.Count(item => item.Status == ImportItemStatus.Provisional && item.ForecastBillingMonth == November));
        Assert.Equal(2, items.Count(item => item.Issues.Any(issue => issue.Code == IngestionIssueCode.UnknownBillingMonth)));
        int purchaseId = Assert.Single(items, item => item.Status == ImportItemStatus.Imported).TransactionId!.Value;

        async Task<MonthlyHistoryResponse> ReadHistoryAsync(DateOnly month) =>
            (await client.GetFromJsonAsync<MonthlyHistoryResponse>($"/api/transaction/history/paged?month={month:yyyy-MM-dd}"))!;

        Assert.Equal("0.00", (await ReadHistoryAsync(October)).ExpenseDecimal);
        Assert.Equal("51.25", (await ReadHistoryAsync(November)).ExpenseDecimal);

        async Task RefreshOpenFinanceAsync()
        {
            await InWorkspaceAsync(factory, user.Workspace.Id, services =>
            {
                var now = DateTimeOffset.UtcNow;
                return services.GetRequiredService<AppDbContext>().PluggyConnections
                    .Where(item => item.ItemId == sandbox.OpenFinanceItem)
                    .ExecuteUpdateAsync(update => update.SetProperty(item => item.NextAttemptAt, now)
                        .SetProperty(item => item.LastSignalAt, now));
            });
            Assert.True(await worker.ProcessNextAsync(default));
        }

        sandbox.ConfirmForecast = true;
        await RefreshOpenFinanceAsync();
        await RefreshOpenFinanceAsync();
        var confirmed = await ReadHistoryAsync(November);
        Assert.Equal("61.25", confirmed.ExpenseDecimal);
        Assert.Equal(3, confirmed.TotalCount);
        Assert.Single(confirmed.Items, item => item.IsBillingPending);
        Assert.Contains(confirmed.Items, item => item.Id == purchaseId);
        Assert.Equal("0.00", (await ReadHistoryAsync(October)).ExpenseDecimal);
        var sourceDecision = await InWorkspaceAsync(factory, user.Workspace.Id, services => services
            .GetRequiredService<AppDbContext>().CardMonthDecisions
            .SingleAsync(record => record.WorkspaceId == user.Workspace.Id));
        Assert.Equal(CardMonthDecisionKind.SourceConfirmed, sourceDecision.Kind);
        Assert.Equal(BillingForecastEvidence.ProviderForecast, sourceDecision.SuggestionEvidence);

        var allBatches = (await client.GetFromJsonAsync<ImportBatchPage>("/api/imports"))!;
        var basic = Assert.Single(allBatches.Items, b => b.ItemCount == 20);
        sandbox.HideLastCredit = true;
        var original = await client.GetFromJsonAsync<ImportBatchDetail>($"/api/imports/{basic.Id}");
        var partial = await RetryAsync(client, basic.Id);
        Assert.Equal(18, partial.Refresh!.Reobserved);
        var missing = Assert.Single(partial.Refresh.MissingItems);
        var saved = original!.Items.Single(i => i.Number == missing);
        var absent = partial.Items.Single(i => i.Number == missing);
        Assert.Equal(saved.Attempts, absent.Attempts);
        Assert.Equal(saved.Status, absent.Status);
        Assert.Equal(saved.ReviewedOperation, absent.ReviewedOperation);
        Assert.Equal(saved.TransactionId, absent.TransactionId);
        Assert.Equal(18, partial.Items.Count(i => i.Attempts > original.Items.Single(o => o.Number == i.Number).Attempts));
        var repeatedPartial = await RetryAsync(client, basic.Id);
        Assert.Equal(18, repeatedPartial.Refresh!.Reobserved);
        Assert.Equal(missing, Assert.Single(repeatedPartial.Refresh.MissingItems));
        Assert.Equal(saved.Attempts, repeatedPartial.Items.Single(i => i.Number == missing).Attempts);
        Assert.Equal(partial.Items.Select(i => i.TransactionId), repeatedPartial.Items.Select(i => i.TransactionId));
        sandbox.HideLastCredit = false;
        sandbox.ReportPurchase = true;
        var refreshed = await RetryAsync(client, basic.Id);
        var purchase = Assert.Single(refreshed.Items, i => i.Issues.Any(issue => issue.Code == IngestionIssueCode.UnknownBillingMonth));
        Assert.NotNull(purchase.BillingMonthReview);
        var manual = refreshed.Items.First(i => i.OperationChoices?.Contains(CardOperationDecision.Purchase) == true);
        using var nature = await PostAsync(client, $"/api/imports/{basic.Id}/items/{manual.Number}/operation",
            new ReviewCardOperationRequest(CardOperationDecision.Purchase));
        nature.EnsureSuccessStatusCode();
        using var assign = await PostAsync(client, $"/api/imports/{basic.Id}/items/{manual.Number}/billing-month",
            new ReviewCardMonthRequest(November));
        assign.EnsureSuccessStatusCode();
        var before = await ReadHistoryAsync(November);
        await RetryAsync(client, basic.Id);
        var again = await RetryAsync(client, basic.Id);
        Assert.Equal(CardOperationDecision.Purchase, again.Items.Single(i => i.Number == manual.Number).ReviewedOperation);
        Assert.Equal(before.TotalCount, (await ReadHistoryAsync(November)).TotalCount);
        Assert.Equal(before.ExpenseDecimal, (await ReadHistoryAsync(November)).ExpenseDecimal);
    }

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

    [PostgresFact]
    public Task PluggyRejectsCollidingMovementAliasesOnTheSamePage() =>
        AssertPluggyRejectsCollidingMovementAliasesAsync(separatePages: false);

    [PostgresFact]
    public Task PluggyRejectsCollidingMovementAliasesAcrossPages() =>
        AssertPluggyRejectsCollidingMovementAliasesAsync(separatePages: true);

    private async Task AssertPluggyRejectsCollidingMovementAliasesAsync(bool separatePages)
    {
        using var sandbox = new CardSandboxFixture();
        await using var factory = CreateFactory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("BankConnections:Profile", "PluggySandbox");
            builder.UseSetting("Pluggy:ClientId", Guid.NewGuid().ToString("N"));
            builder.UseSetting("Pluggy:ClientSecret", Guid.NewGuid().ToString("N"));
            builder.UseSetting("Pluggy:WebhookSecret", Guid.NewGuid().ToString("N"));
            builder.UseSetting("Pluggy:SandboxConnectorId", sandbox.ConnectorId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.ConfigureServices(services =>
            {
                services.Remove(services.Single(service => service.ServiceType == typeof(IHostedService) &&
                    service.ImplementationType == typeof(PluggySyncWorker)));
                services.AddScoped(provider => new PluggyClient(sandbox.Client, provider.GetRequiredService<PluggyOptions>()));
            });
        });
        var (user, _) = await CreateUsersAsync(factory);
        var workspace = user.Workspace.Id;
        var source = await InWorkspaceAsync(factory, workspace, async services =>
        {
            var database = services.GetRequiredService<AppDbContext>();
            var references = services.GetRequiredService<IIngestionReferenceStore>();
            Guid id = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
            database.PluggyConnections.Add(new()
            {
                ItemId = sandbox.BasicItem, SourceId = id, WorkspaceId = workspace,
                Profile = BankConnectionProfile.PluggySandbox, ConnectorId = sandbox.ConnectorId,
                InstitutionKey = FormattableString.Invariant($"connector:{sandbox.ConnectorId}"),
                NextAttemptAt = DateTimeOffset.UtcNow
            });
            await database.SaveChangesAsync();
            return id;
        });

        var worker = new PluggySyncWorker(factory.Services.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System, NullLogger<PluggySyncWorker>.Instance);
        Assert.True(await worker.ProcessNextAsync(default));
        using var browser = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(browser, username: user.Username);
        var batches = (await browser.GetFromJsonAsync<ImportBatchPage>("/api/imports"))!;
        Guid batch = Assert.Single(batches.Items).Id;

        Task<string> ReadHistoryStateAsync() => InWorkspaceAsync(factory, workspace, async services =>
        {
            var database = services.GetRequiredService<AppDbContext>();
            var entries = await database.ImportBatchItems.AsNoTracking().Where(i => i.BatchId == batch)
                .OrderBy(i => i.Number).Select(i => new { i.Payload, i.Attempts, i.Status, i.TransactionId }).ToListAsync();
            Assert.Contains(entries, i => i.Status == ImportItemStatus.NeedsReview);
            var references = await database.IngestionMovementReferences.AsNoTracking().Where(r => r.SourceId == source)
                .OrderBy(r => r.ExternalMovementRef).Select(r => new { r.ExternalMovementRef, r.TransactionId }).ToListAsync();
            var batchCount = await database.ImportBatches.CountAsync(b => b.SourceId == source);
            var ledger = await database.Transactions.AsNoTracking().Where(t => t.WorkspaceId == workspace)
                .OrderBy(t => t.Id).Select(t => new { t.Id, t.Amount, t.ReviewedBillingMonth }).ToListAsync();
            Assert.NotEmpty(ledger);
            return JsonSerializer.Serialize(new { entries, references, batchCount, ledger });
        });

        async Task ReconnectAsync()
        {
            sandbox.ReturnOldAndNew = false;
            sandbox.RotateCreditId = true;
            const string path = "/api/pluggy/connect/attempts";
            using var start = await PostAsync(browser, path, new StartPluggyConnection(source));
            start.EnsureSuccessStatusCode();
            var attempt = (await start.Content.ReadFromJsonAsync<PluggyConnectSession>())!;
            var alias = new PluggyAccountAlias(sandbox.BasicCard, sandbox.BasicCard,
                new() { [sandbox.ReplacementCreditId] = sandbox.OriginalCreditId });
            using var complete = await PostAsync(browser, $"{path}/{attempt.AttemptId:D}/complete",
                new CompletePluggyConnection(sandbox.BasicItem, Mappings: [alias]));
            complete.EnsureSuccessStatusCode();
            Assert.Equal(source, (await complete.Content.ReadFromJsonAsync<PluggyLinkResult>())!.SourceId);
            sandbox.ReturnOldAndNew = true;
            sandbox.SplitCollisionPages = separatePages;
        }

        async Task AssertSuspendedAsync()
        {
            var connections = (await browser.GetFromJsonAsync<PluggySyncOverview[]>("/api/pluggy/status"))!;
            Assert.Equal(BankConnectionStatus.AwaitingReconciliation, Assert.Single(connections).Status);
            Assert.False(await worker.ProcessNextAsync(default));
        }

        var originalHistory = await ReadHistoryStateAsync();
        await ReconnectAsync();
        if (separatePages)
        {
            // Exercite a leitura incremental, cujo filtro de data pode omitir o ID original.
            await InWorkspaceAsync(factory, workspace, services => services.GetRequiredService<AppDbContext>()
                .PluggyConnections.Where(connection => connection.SourceId == source)
                .ExecuteUpdateAsync(update => update.SetProperty(connection => connection.LastSuccessAt, connection => connection.LastSignalAt)));
        }
        Assert.True(await worker.ProcessNextAsync(default));
        await AssertSuspendedAsync();
        Assert.Equal(separatePages ? 1 : 0, sandbox.CollisionContinuationReads);
        Assert.Equal(originalHistory, await ReadHistoryStateAsync());

        await ReconnectAsync();
        using var retry = await PostAsync(browser, $"/api/imports/{batch:D}/retry", new { });
        Assert.Equal(HttpStatusCode.Conflict, retry.StatusCode);
        Assert.Contains("referências conflitantes", await retry.Content.ReadAsStringAsync());
        await AssertSuspendedAsync();
        Assert.Equal(separatePages ? 2 : 0, sandbox.CollisionContinuationReads);
        Assert.Equal(originalHistory, await ReadHistoryStateAsync());
    }

    private sealed class CardSandboxFixture : HttpMessageHandler
    {
        private readonly Guid basicCard = Guid.NewGuid();
        private readonly Guid openFinanceCard = Guid.NewGuid();
        private readonly Guid basicBill = Guid.NewGuid();
        private readonly Guid previousBill = Guid.NewGuid();
        private readonly Guid openFinanceBill = Guid.NewGuid();
        private readonly Guid forecastPurchase = Guid.NewGuid();
        private readonly Guid cyclePurchase = Guid.NewGuid();
        private readonly Guid conflictingPurchase = Guid.NewGuid();
        private readonly Guid wrongCardPurchase = Guid.NewGuid();
        private readonly Guid basicPurchase = Guid.NewGuid();
        private readonly Guid[] ambiguousCredits = Enumerable.Range(0, 19).Select(_ => Guid.NewGuid()).ToArray();
        private readonly Guid[] cashbacks = Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).ToArray();
        private readonly Guid[] payments = [Guid.NewGuid(), Guid.NewGuid()];

        internal Guid BasicItem { get; } = Guid.NewGuid();
        internal Guid OpenFinanceItem { get; } = Guid.NewGuid();
        internal int ConnectorId { get; } = Random.Shared.Next(100_000, 200_000);
        internal Guid BasicCard => basicCard;
        internal Guid OriginalCreditId => ambiguousCredits[0];
        internal Guid ReplacementCreditId { get; } = Guid.NewGuid();
        internal bool RotateCreditId { get; set; }
        internal bool ReturnOldAndNew { get; set; }
        internal bool SplitCollisionPages { get; set; }
        internal int CollisionContinuationReads { get; private set; }
        internal bool HideLastCredit { get; set; }
        internal bool ReportPurchase { get; set; }
        internal bool ConfirmForecast { get; set; }
        internal HttpClient Client { get; }

        internal CardSandboxFixture() =>
            Client = new(this, disposeHandler: false) { BaseAddress = new Uri("https://api.pluggy.ai") };

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri uri = request.RequestUri!;
            var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query);
            bool basic = query.GetValueOrDefault("itemId") == BasicItem.ToString("D") ||
                query.GetValueOrDefault("accountId") == basicCard.ToString("D");
            object payload = uri.AbsolutePath switch
            {
                "/auth" => new { apiKey = Guid.NewGuid().ToString("N") },
                "/connect_token" => new { accessToken = Guid.NewGuid().ToString("N") },
                "/accounts" => new
                {
                    results = new[]
                    {
                        new { id = basic ? basicCard : openFinanceCard, itemId = basic ? BasicItem : OpenFinanceItem,
                            type = "CREDIT", subtype = "CREDIT_CARD", currencyCode = "BRL" }
                    }
                },
                "/bills" => new
                {
                    results = basic
                        ? new[] { Bill(basicBill, "2026-11-09", "2026-11-02") }
                        : new[] { Bill(previousBill, "2026-10-09", "2026-10-02"), Bill(openFinanceBill, "2026-11-09", "2026-11-02") }
                },
                "/v2/transactions" when basic && ReturnOldAndNew && query.ContainsKey("createdAtFrom") =>
                    new { results = BasicMovements() },
                "/v2/transactions" when basic && ReturnOldAndNew =>
                    CollidingMovements(query.ContainsKey("after")),
                "/v2/transactions" when !query.ContainsKey("dateFrom") =>
                    new { results = basic ? BasicMovements() : OpenFinanceMovements() },
                _ when uri.AbsolutePath.StartsWith("/items/", StringComparison.Ordinal) => new
                {
                    id = Guid.Parse(uri.Segments.Last()), status = "UPDATED", lastUpdatedAt = DateTimeOffset.UtcNow.AddSeconds(1),
                    connector = new
                    {
                        id = ConnectorId, isSandbox = true,
                        isOpenFinance = uri.Segments.Last() == OpenFinanceItem.ToString("D")
                    }
                },
                _ => throw new InvalidOperationException()
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(payload) });
        }

        private object CollidingMovements(bool continuation)
        {
            var original = Movement(OriginalCreditId, basicCard, "Outro movimento fictício", "CREDIT", -99m,
                operation: "PAGAMENTO");
            if (continuation)
            {
                CollisionContinuationReads++;
                return new { results = new[] { original } };
            }
            return SplitCollisionPages
                ? new { results = BasicMovements(), next = "?after=collision" }
                : new { results = BasicMovements().Append(original) };
        }

        private IEnumerable<object> BasicMovements() =>
            ambiguousCredits.Take(ambiguousCredits.Length - (HideLastCredit ? 1 : 0)).Select((id, index) => Movement(index == 0 && RotateCreditId ? ReplacementCreditId : id, basicCard, "Crédito sintético sem detalhes", "CREDIT", -23m,
                operation: ReportPurchase && index == 0 ? "PAGAMENTO" : null))
                .Append(Movement(basicPurchase, basicCard, "Parcela sintética", "CREDIT", -51.25m,
                    metadata: new { billId = basicBill, installmentNumber = 2, totalInstallments = 3 }));

        private IEnumerable<object> OpenFinanceMovements() =>
            cashbacks.Select(id => Movement(id, openFinanceCard, "Crédito sintético de recompensa", "DEBIT", 19m,
                    "CASHBACK", new { billPostDate = "2026-10-29", billForecastDate = "2026-11" }))
                .Append(Movement(payments[0], openFinanceCard, "Pagamento sintético vinculado", "CREDIT", -37m,
                    "PAGAMENTO_FATURA", new { billId = openFinanceBill }))
                .Append(Movement(payments[1], openFinanceCard, "Pagamento sintético sem fatura", "CREDIT", -29m,
                    "PAGAMENTO_FATURA", date: "2025-04-29T00:00:00Z"))
                .Append(Movement(forecastPurchase, openFinanceCard, "Compra sintética com previsão", "DEBIT", 10m,
                    metadata: new { billForecastDate = "2026-11", billId = ConfirmForecast ? openFinanceBill : (Guid?)null }))
                .Append(Movement(cyclePurchase, openFinanceCard, "Compra sintética no ciclo", "DEBIT", 17m,
                    metadata: new { billPostDate = "2026-10-29" }))
                .Append(Movement(conflictingPurchase, openFinanceCard, "Compra sintética com datas conflitantes", "DEBIT", 19m,
                    metadata: new { billPostDate = "2026-10-29", billForecastDate = "2026-10" }))
                .Append(Movement(wrongCardPurchase, openFinanceCard, "Compra sintética com fatura externa", "DEBIT", 25m,
                    metadata: new { billId = basicBill }));

        private static object Bill(Guid id, string dueDate, string billClosingDate) => new { id, dueDate, billClosingDate };

        private static object Movement(Guid id, Guid accountId, string description, string type, decimal amount,
            string? operation = null, object? metadata = null, string date = "2026-10-29T00:00:00Z") => new
            {
                id, accountId, description, type, amount, currencyCode = "BRL", date,
                status = "POSTED", operationType = operation, creditCardMetadata = metadata
            };
    }

    private sealed class SandboxFixture : HttpMessageHandler
    {
        private readonly Guid firstAccount = Guid.NewGuid();
        private readonly Guid secondAccount = Guid.NewGuid();
        private readonly Guid purchase = Guid.NewGuid();
        private readonly Guid extra = Guid.NewGuid();
        private readonly Guid otherPurchase = Guid.NewGuid();
        internal Guid FirstItem { get; } = Guid.NewGuid();
        internal Guid SecondItem { get; } = Guid.NewGuid();
        internal bool FailSecondPage { get; set; } = true;
        internal Func<CancellationToken, Task>? BeforeTransactionsAsync { get; set; }
        internal decimal FirstAmount { get; set; } = 20m;
        internal HttpClient Client { get; }

        internal SandboxFixture() =>
            Client = new(this, disposeHandler: false) { BaseAddress = new Uri("https://api.pluggy.ai") };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri uri = request.RequestUri!;
            var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query);
            if (uri.AbsolutePath == "/v2/transactions" && BeforeTransactionsAsync is { } wait)
                await wait(cancellationToken);
            var response = uri.AbsolutePath switch
            {
                "/auth" => Ok(new { apiKey = Guid.NewGuid().ToString("N") }),
                "/accounts" => Ok(new
                {
                    results = new[] { Account(Guid.Parse(query["itemId"].ToString())) },
                    totalPages = 1
                }),
                "/v2/transactions" when query["accountId"] == firstAccount.ToString("D") && query.ContainsKey("after") =>
                    FailSecondPage ? new(HttpStatusCode.TooManyRequests) :
                        Ok(new { results = new[] { Movement(extra, firstAccount, 11m) }, next = (string?)null }),
                "/v2/transactions" when query["accountId"] == firstAccount.ToString("D") =>
                    Ok(new { results = new[] { Movement(purchase, firstAccount, FirstAmount) }, next = "?after=next-page" }),
                "/v2/transactions" => Ok(new
                {
                    results = new[] { Movement(otherPurchase, secondAccount, 23m) }, next = (string?)null
                }),
                _ when uri.AbsolutePath.StartsWith("/items/", StringComparison.Ordinal) => Ok(new
                {
                    id = Guid.Parse(uri.Segments.Last()), connector = new { id = 1, isSandbox = true }, status = "UPDATED"
                }),
                _ => new(HttpStatusCode.NotFound)
            };
            return response;
        }

        private object Account(Guid itemId) =>
            new { id = itemId == FirstItem ? firstAccount : secondAccount, itemId, type = "BANK", currencyCode = "BRL" };

        private static object Movement(Guid id, Guid accountId, decimal amount) =>
            new { id, accountId, amount = -amount, date = "2026-10-02", description = "Compra fictícia", type = "DEBIT" };

        private static HttpResponseMessage Ok(object value) => new(HttpStatusCode.OK) { Content = JsonContent.Create(value) };
    }

    [PostgresFact]
    public async Task OlderPendingBatchRemainsReachableThroughPagination()
    {
        await using var factory = CreateFactory();
        var (user, other) = await CreateUsersAsync(factory);
        Guid oldest = await InWorkspaceAsync(factory, user.Workspace.Id, async services =>
        {
            var imports = services.GetRequiredService<IImportService>();
            var references = services.GetRequiredService<IIngestionReferenceStore>();
            var account = await services.GetRequiredService<IAccountService>().CreateAsync(new("Conta fictícia"), default);
            Guid source = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
            await references.BindAccountAsync(source, "conta", account.Id, IngestionAccountKind.BankAccount, default);
            var movement = new IngestionMovementInput(source, "conta", "pendente", October, "Lote antigo fictício",
                IngestionDirection.Debit, 83.42m, "BRL");
            Guid first = await imports.RecordAsync(source, [movement], default);
            for (int number = 1; number <= 50; number++)
            {
                await imports.RecordAsync(source, [movement with { ExternalMovementRef = $"novo-{number}" }], default);
            }
            return first;
        });
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(client, username: user.Username);
        using var otherClient = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var otherLogin = await TestSession.LoginAsync(otherClient, username: other.Username);

        var firstPage = (await client.GetFromJsonAsync<ImportBatchPage>("/api/imports"))!;
        Assert.Equal(1, firstPage.Page);
        Assert.Equal(50, firstPage.Items.Count);
        Assert.True(firstPage.HasNext);
        Assert.DoesNotContain(firstPage.Items, item => item.Id == oldest);
        var secondPage = (await client.GetFromJsonAsync<ImportBatchPage>("/api/imports?page=2"))!;
        Assert.Equal(2, secondPage.Page);
        Assert.False(secondPage.HasNext);
        var olderBatch = Assert.Single(secondPage.Items);
        Assert.Equal(oldest, olderBatch.Id);
        Assert.Equal(1, olderBatch.PendingCount);
        Assert.Equal(ImportItemStatus.Imported, Assert.Single((await RetryAsync(client, olderBatch.Id)).Items).Status);
        Assert.Empty((await otherClient.GetFromJsonAsync<ImportBatchPage>("/api/imports?page=2"))!.Items);
        using var invalid = await client.GetAsync("/api/imports?page=0");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [PostgresFact]
    public async Task ManualCardExpenseMovesToTheConfirmedMonthAndKeepsItsVersionedIdentity()
    {
        using var factory = CreateFactory();
        var (owner, _) = await CreateUsersAsync(factory);
        var account = await InWorkspaceAsync(factory, owner.Workspace.Id, services =>
            services.GetRequiredService<IAccountService>().CreateAsync(new("Cartão fictício", IngestionAccountKind.CreditCard), default));
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(client, username: owner.Username);
        using var created = await PostAsync(client, "/api/transaction/manual-expense",
            new ManualTransactionRequest(account.Id, "Compra fictícia", 54.31m, October.AddDays(19)));
        created.EnsureSuccessStatusCode();
        var pending = (await created.Content.ReadFromJsonAsync<AccountTransactionResponse>())!;
        Assert.True(pending.IsBillingPending);
        using var update = new HttpRequestMessage(HttpMethod.Put, $"/api/transaction/manual-expense/{pending.Id}")
        {
            Content = JsonContent.Create(new ManualTransactionRequest(account.Id, pending.Description, pending.Amount,
                pending.TransactionDate, November.AddDays(9)))
        };
        update.Headers.Add("X-CSRF-Token", await TestSession.GetCsrfAsync(client));
        update.Headers.Add("X-Transaction-Version", pending.Version.ToString(System.Globalization.CultureInfo.InvariantCulture));
        using var applied = await client.SendAsync(update);
        applied.EnsureSuccessStatusCode();

        var october = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01"))!;
        var november = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-11-01"))!;
        Assert.Empty(october.Items);
        Assert.Equal("54.31", november.ExpenseDecimal);
        Assert.Equal(pending.Id, Assert.Single(november.Items).Id);
        Assert.False(Assert.Single(november.Items).IsBillingPending);
    }

    [PostgresFact]
    public async Task MatchingConfirmedChargeMovesExistingEntryToItsBillingMonth()
    {
        await using var factory = CreateFactory();
        var (user, _) = await CreateUsersAsync(factory);
        Guid workspace = user.Workspace.Id;
        var (charge, entryId, categoryId, batchId) = await InWorkspaceAsync(factory, workspace, async services =>
        {
            var accounts = services.GetRequiredService<IAccountService>();
            var ledger = services.GetRequiredService<ITransactionService>();
            var references = services.GetRequiredService<IIngestionReferenceStore>();
            var card = await accounts.CreateAsync(new("Cartão fictício"), default);
            var category = await services.GetRequiredService<ICategoryService>().CreateAsync(new("Mercado"), default);
            await services.GetRequiredService<ICategoryLimitService>().CreateAsync(new(category.Id, 500), default);
            var purchaseDate = October.AddDays(28);
            var entry = await ledger.CreateManualExpenseAsync(new(card.Id, "Compra manual fictícia", 50.25m, purchaseDate), default);
            await ledger.SetCategoryAsync(entry.Id, new(category.Id), default);
            Guid source = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
            await references.BindAccountAsync(source, "cartao", card.Id, IngestionAccountKind.CreditCard, default);
            var movement = new IngestionMovementInput(source, "cartao", "compra-1", purchaseDate, "Compra fictícia",
                IngestionDirection.Debit, 50.25m, "BRL", OperationHint: IngestionOperationHint.CardCharge,
                Card: new(IngestionBillingStatus.Confirmed, purchaseDate, BillingDueDate: November.AddDays(9)));
            Guid batch = await services.GetRequiredService<IImportService>().RecordAsync(source, [movement], default);
            return (movement, entry.Id, category.Id, batch);
        });

        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(client, username: user.Username);
        await AssertOctoberTotalsAsync(client, "0.00", "0.00");
        var pending = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-10-01"))!;
        Assert.True(Assert.Single(pending.Items).IsBillingPending);
        Assert.Equal("0.00", pending.ExpenseDecimal);
        var review = Assert.Single((await RetryAsync(client, batchId)).Items);
        Assert.Equal(ImportItemStatus.PossibleDuplicate, review.Status);
        Assert.Equal(charge.Card!.BillingDueDate, Assert.Single(review.Matches).BillingDueDateToApply);
        using var confirmed = await PostAsync(client, $"/api/imports/{batchId}/items/1/resolve",
            new ResolveImportItemRequest(ImportReviewDecision.MatchExisting, entryId));
        confirmed.EnsureSuccessStatusCode();

        Guid replay = await RecordAsync(factory, workspace, charge);
        Assert.Equal(entryId, Assert.Single((await RetryAsync(client, replay)).Items).TransactionId);
        await AssertOctoberTotalsAsync(client, "0.00", "0.00");
        var november = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-11-01"))!;
        var entryInBill = Assert.Single(november.Items);
        Assert.Equal((entryId, categoryId, charge.MovementDate, charge.Card.BillingDueDate),
            (entryInBill.Id, entryInBill.CategoryId!.Value, entryInBill.TransactionDate, entryInBill.BillingDueDate));
        Assert.False(Assert.Single(pending.Items).IsBankLinked);
        Assert.True(entryInBill.IsBankLinked);
        using var edit = new HttpRequestMessage(HttpMethod.Put, $"/api/transaction/manual-expense/{entryId}")
        {
            Content = JsonContent.Create(new ManualTransactionRequest(entryInBill.AccountId, entryInBill.Description,
                49.99m, entryInBill.TransactionDate, entryInBill.BillingDueDate))
        };
        edit.Headers.Add("X-CSRF-Token", await TestSession.GetCsrfAsync(client));
        edit.Headers.Add("X-Transaction-Version", entryInBill.Version.ToString(System.Globalization.CultureInfo.InvariantCulture));
        using var rejected = await client.SendAsync(edit);
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.True(entryInBill.CategoryManuallySet);
        var summary = (await client.GetFromJsonAsync<MonthlyInsightsResponse>("/api/transaction/history/insights?month=2026-11-01"))!;
        var limit = (await client.GetFromJsonAsync<CategoryLimitUsageResponse>("/api/category-limits/usage?month=2026-11-01"))!;
        Assert.Equal("50.25", november.ExpenseDecimal);
        Assert.Equal(november.ExpenseDecimal, summary.ExpenseDecimal);
        Assert.Equal(november.ExpenseDecimal, Assert.Single(limit.Items).SpentDecimal);
    }

    [PostgresFact]
    public async Task RetryKeepsDuplicateInReviewWhenItsCandidateChanges()
    {
        await AssertReviewSurvivesCandidateChangeAsync(deleteCandidate: false);
        await AssertReviewSurvivesCandidateChangeAsync(deleteCandidate: true);
    }

    private static async Task AssertReviewSurvivesCandidateChangeAsync(bool deleteCandidate)
    {
        await using var factory = CreateFactory();
        var (user, _) = await CreateUsersAsync(factory);
        Guid workspace = user.Workspace.Id;
        var (accountId, entryId, movement) = await InWorkspaceAsync(factory, workspace, async services =>
        {
            var account = await services.GetRequiredService<IAccountService>().CreateAsync(new("Conta fictícia"), default);
            var ledger = services.GetRequiredService<ITransactionService>();
            var references = services.GetRequiredService<IIngestionReferenceStore>();
            var entry = await ledger.CreateManualExpenseAsync(new(account.Id, "Compra fictícia", 83.42m, October), default);
            Guid source = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
            await references.BindAccountAsync(source, "conta", account.Id, IngestionAccountKind.BankAccount, default);
            return (account.Id, entry.Id, new IngestionMovementInput(source, "conta", "compra", October,
                "Compra da origem", IngestionDirection.Debit, 83.42m, "BRL"));
        });
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(client, username: user.Username);
        Guid batch = await RecordAsync(factory, workspace, movement);
        var review = Assert.Single((await RetryAsync(client, batch)).Items);
        Assert.Equal(ImportItemStatus.PossibleDuplicate, review.Status);
        Assert.Equal(entryId, Assert.Single(review.Matches).Id);

        await InWorkspaceAsync(factory, workspace, async services =>
        {
            var ledger = services.GetRequiredService<ITransactionService>();
            if (deleteCandidate)
            {
                await ledger.DeleteManualExpenseAsync(entryId, default);
            }
            else
            {
                await ledger.UpdateManualExpenseAsync(entryId, new(accountId, "Valor corrigido", 90m, October), default);
            }
            return true;
        });
        var retried = Assert.Single((await RetryAsync(client, batch)).Items);
        Assert.Equal(ImportItemStatus.PossibleDuplicate, retried.Status);
        Assert.Equal(review.Attempts, retried.Attempts);
        Assert.Empty(retried.Matches);
        Assert.Null(retried.TransactionId);
        string history = "/api/transaction/history/paged?month=2026-10-01";
        var beforeDecision = (await client.GetFromJsonAsync<MonthlyHistoryResponse>(history))!;
        Assert.Equal(deleteCandidate ? "0.00" : "90.00", beforeDecision.ExpenseDecimal);

        string resolve = $"/api/imports/{batch}/items/1/resolve";
        using var outdated = await PostAsync(client, resolve, new ResolveImportItemRequest(ImportReviewDecision.MatchExisting, entryId));
        Assert.Equal(HttpStatusCode.Conflict, outdated.StatusCode);
        using var separate = await PostAsync(client, resolve, new ResolveImportItemRequest(ImportReviewDecision.KeepSeparate, null));
        separate.EnsureSuccessStatusCode();
        Assert.Equal(ImportItemStatus.Imported, Assert.Single((await RetryAsync(client, batch)).Items).Status);
        Assert.Equal(deleteCandidate ? "83.42" : "173.42",
            (await client.GetFromJsonAsync<MonthlyHistoryResponse>(history))!.ExpenseDecimal);
    }

    [PostgresFact]
    public async Task OnlyConfirmedChargesAndCoveredPaymentPostToLedger()
    {
        await AssertBillPaymentAsync(debitFirst: false, markedDebit: false);
        await AssertBillPaymentAsync(debitFirst: true, markedDebit: true);
        await AssertBillPaymentAsync(debitFirst: true, markedDebit: false);
    }

    private static async Task AssertBillPaymentAsync(bool debitFirst, bool markedDebit)
    {
        await using var factory = CreateFactory();
        var (user, _) = await CreateUsersAsync(factory);
        Guid workspace = user.Workspace.Id;
        var (charge, pay) = await InWorkspaceAsync(factory, workspace, async services =>
        {
            var accounts = services.GetRequiredService<IAccountService>();
            var references = services.GetRequiredService<IIngestionReferenceStore>();
            var card = await accounts.CreateAsync(new("Cartão fictício"), default);
            var bank = await accounts.CreateAsync(new("Banco fictício"), default);
            Guid source = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
            await references.BindAccountAsync(source, "cartao", card.Id, IngestionAccountKind.CreditCard, default);
            await references.BindAccountAsync(source, "pagadora", bank.Id, IngestionAccountKind.BankAccount, default);
            var purchase = new IngestionMovementInput(source, "cartao", "parcela-1", October.AddDays(28), "Compra fictícia",
                IngestionDirection.Debit, 300m, "BRL", OperationHint: IngestionOperationHint.CardCharge,
                Card: new(IngestionBillingStatus.Forecast, October.AddDays(28), 1, 3, ForecastBillingMonth: November));
            var payment = new IngestionMovementInput(source, "cartao", "pagamento", November.AddDays(9), "Pagamento fictício",
                IngestionDirection.Credit, 300m, "BRL", OperationHint: IngestionOperationHint.CardBillPayment,
                BillPayment: new("pagadora", November.AddDays(9), ["parcela-1"], new("debito-fatura", November.AddDays(8))));
            return (purchase, payment);
        });
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(client, username: user.Username);
        var debit = new IngestionMovementInput(pay.SourceRef, "pagadora", "debito-fatura", November.AddDays(8),
            "Débito fictício", IngestionDirection.Debit, 300m, "BRL",
            OperationHint: markedDebit ? IngestionOperationHint.CardBillPayment : null);
        Guid debitBatch = await RecordAsync(factory, workspace, debit);
        int? previousDebitId = null;
        if (debitFirst)
        {
            var firstDebit = Assert.Single((await RetryAsync(client, debitBatch)).Items);
            Assert.Equal(markedDebit ? ImportItemStatus.NeedsReview : ImportItemStatus.Imported, firstDebit.Status);
            previousDebitId = firstDebit.TransactionId;
        }
        Guid provisional = await RecordAsync(factory, workspace, charge);
        var estimated = Assert.Single((await RetryAsync(client, provisional)).Items);
        Assert.Equal(ImportItemStatus.Provisional, estimated.Status);
        Guid paymentBatch = await RecordAsync(factory, workspace, pay);
        Assert.Equal(ImportItemReason.BillCoverageIncomplete,
            Assert.Single((await RetryAsync(client, paymentBatch)).Items).Reason);
        Guid confirmed = await RecordAsync(factory, workspace, charge with
        {
            Card = charge.Card! with
            {
                BillingStatus = IngestionBillingStatus.Confirmed, BillingDueDate = November.AddDays(9), ForecastBillingMonth = null
            }
        });
        var confirmedCharge = Assert.Single((await RetryAsync(client, confirmed)).Items);
        Assert.Equal(ImportItemStatus.AlreadyImported, confirmedCharge.Status);
        Assert.Equal(estimated.TransactionId, confirmedCharge.TransactionId);
        var transfer = Assert.Single((await RetryAsync(client, paymentBatch)).Items);
        Assert.Equal(previousDebitId is null ? ImportItemStatus.Imported : ImportItemStatus.AlreadyImported, transfer.Status);
        Assert.NotNull(transfer.TransactionId);
        if (previousDebitId.HasValue)
        {
            Assert.Equal(previousDebitId, transfer.TransactionId);
        }
        Assert.Equal(transfer.TransactionId, Assert.Single((await RetryAsync(client, debitBatch)).Items).TransactionId);
        Guid replay = await RecordAsync(factory, workspace, debit, pay);
        Assert.All((await RetryAsync(client, replay)).Items, item =>
        {
            Assert.Equal(ImportItemStatus.AlreadyImported, item.Status);
            Assert.Equal(transfer.TransactionId, item.TransactionId);
        });
        var november = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-11-01"))!;
        Assert.Equal("300.00", november.ExpenseDecimal);
        Assert.Equal("0.00", november.IncomeDecimal);
        Assert.Equal(transfer.TransactionId, Assert.Single(november.Items, transaction => transaction.Type == TransactionType.Transfer).Id);
        Assert.Equal(2, november.TotalCount);
        var october = (await client.GetFromJsonAsync<MonthlyInsightsResponse>("/api/transaction/history/insights?month=2026-10-01"))!;
        Assert.Equal("0.00", october.ExpenseDecimal);
    }

    [PostgresFact]
    public async Task GoalCreationReplaysConcurrentRequestsAndKeepsTheOriginalPayload()
    {
        await using var factory = CreateFactory();
        var (user, other) = await CreateUsersAsync(factory);
        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var otherClient = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(client, username: user.Username);
        using var otherLogin = await TestSession.LoginAsync(otherClient, username: other.Username);
        const string path = "/api/savings-goals";
        var payload = new SavingsGoalRequest("Viagem", 1200m, new(2099, 12, 1));
        Guid key = Guid.NewGuid();

        using var missingKey = await PostAsync(client, path, payload);
        Assert.Equal(HttpStatusCode.BadRequest, missingKey.StatusCode);
        Task<HttpResponseMessage> firstRequest = PostAsync(client, path, payload, key);
        Task<HttpResponseMessage> replayRequest = PostAsync(client, path, payload, key);
        await Task.WhenAll(firstRequest, replayRequest);
        using var first = await firstRequest;
        using var replay = await replayRequest;
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        var goal = (await first.Content.ReadFromJsonAsync<SavingsGoalResponse>())!;
        Assert.Equal(goal.Id, (await replay.Content.ReadFromJsonAsync<SavingsGoalResponse>())!.Id);
        Assert.Single((await client.GetFromJsonAsync<SavingsGoalResponse[]>(path))!);

        using var edit = new HttpRequestMessage(HttpMethod.Put, $"{path}/{goal.Id}")
        {
            Content = JsonContent.Create(payload with { Name = "Viagem revista", TargetAmount = 1500m })
        };
        edit.Headers.Add("X-CSRF-Token", await TestSession.GetCsrfAsync(client));
        edit.Headers.Add("X-Savings-Goal-Version", goal.Version.ToString());
        using var edited = await client.SendAsync(edit);
        edited.EnsureSuccessStatusCode();
        using var original = await PostAsync(client, path, payload, key);
        original.EnsureSuccessStatusCode();
        var current = (await original.Content.ReadFromJsonAsync<SavingsGoalResponse>())!;
        Assert.Equal(goal.Id, current.Id);
        Assert.Equal("1500.00", current.TargetAmountDecimal);

        using var changed = await PostAsync(client, path, payload with { TargetAmount = 1500m }, key);
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        using var isolated = await PostAsync(otherClient, path, payload, key);
        Assert.Equal(HttpStatusCode.Created, isolated.StatusCode);
        Assert.NotEqual(goal.Id, (await isolated.Content.ReadFromJsonAsync<SavingsGoalResponse>())!.Id);
    }

    [PostgresFact]
    public async Task GoalContributionKeepsItsTransferThroughReconciliationAndReplay()
    {
        await using var factory = CreateFactory();
        var (user, other) = await CreateUsersAsync(factory);
        Guid workspace = user.Workspace.Id;
        var (bankId, cardId, charge, payment) = await InWorkspaceAsync(factory, workspace, async services =>
        {
            var accounts = services.GetRequiredService<IAccountService>();
            var references = services.GetRequiredService<IIngestionReferenceStore>();
            var bank = await accounts.CreateAsync(new("Banco fictício"), default);
            var card = await accounts.CreateAsync(new("Cartão fictício"), default);
            Guid source = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
            await references.BindAccountAsync(source, "banco", bank.Id, IngestionAccountKind.BankAccount, default);
            await references.BindAccountAsync(source, "cartao", card.Id, IngestionAccountKind.CreditCard, default);
            var charge = new IngestionMovementInput(source, "cartao", "compra", October.AddDays(27), "Compra fictícia",
                IngestionDirection.Debit, 300m, "BRL", OperationHint: IngestionOperationHint.CardCharge,
                Card: new(IngestionBillingStatus.Confirmed, October.AddDays(27), BillingDueDate: November.AddDays(8)));
            var payment = new IngestionMovementInput(source, "cartao", "pagamento", November.AddDays(8), "Pagamento fictício",
                IngestionDirection.Credit, 300m, "BRL", OperationHint: IngestionOperationHint.CardBillPayment,
                BillPayment: new("banco", November.AddDays(8), ["compra"]));
            return (bank.Id, card.Id, charge, payment);
        });

        using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var otherClient = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var login = await TestSession.LoginAsync(client, username: user.Username);
        using var otherLogin = await TestSession.LoginAsync(otherClient, username: other.Username);
        using var transferResponse = await PostAsync(client, "/api/transaction/manual-transfer",
            new ManualTransferRequest(bankId, cardId, "Pagamento fictício", 300m, November.AddDays(8)));
        transferResponse.EnsureSuccessStatusCode();
        var transfer = (await transferResponse.Content.ReadFromJsonAsync<AccountTransactionResponse>())!;
        using var goalResponse = await PostAsync(client, "/api/savings-goals",
            new SavingsGoalRequest("Viagem", 1200m, new(2099, 12, 1)), Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Created, goalResponse.StatusCode);
        var goal = (await goalResponse.Content.ReadFromJsonAsync<SavingsGoalResponse>())!;
        string path = $"/api/savings-goals/{goal.Id}";
        string contributionPath = $"{path}/contributions/{Guid.NewGuid()}";

        var available = (await client.GetFromJsonAsync<SavingsTransferPage>("/api/savings-goals/available-transfers"))!;
        var availableTransfer = Assert.Single(available.Items);
        Assert.Equal(transfer.Id, availableTransfer.Id);
        Assert.Equal("Banco fictício", availableTransfer.SourceAccountName);
        Assert.Equal("Cartão fictício", availableTransfer.DestinationAccountName);
        using var forbidden = await SaveContributionAsync(otherClient, contributionPath, new(300m, transfer.Id));
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
        using var otherGoalResponse = await PostAsync(otherClient, "/api/savings-goals",
            new SavingsGoalRequest("Meta de outro espaço", 500m, new(2099, 12, 1)), Guid.NewGuid());
        otherGoalResponse.EnsureSuccessStatusCode();
        var otherGoal = (await otherGoalResponse.Content.ReadFromJsonAsync<SavingsGoalResponse>())!;
        using var crossTransfer = await SaveContributionAsync(otherClient,
            $"/api/savings-goals/{otherGoal.Id}/contributions/{Guid.NewGuid()}", new(300m, transfer.Id));
        Assert.Equal(HttpStatusCode.NotFound, crossTransfer.StatusCode);

        await AssertOwnTransferConstraintAsync(factory, other.Workspace.Id, otherGoal.Id, transfer.Id);

        using var saved = await SaveContributionAsync(client, contributionPath, new(300m, transfer.Id));
        saved.EnsureSuccessStatusCode();
        var contribution = (await saved.Content.ReadFromJsonAsync<SavingsContributionResponse>())!;
        Assert.Equal(availableTransfer, contribution.Transfer);
        using var replay = await SaveContributionAsync(client, contributionPath, new(300m, transfer.Id));
        Assert.Equal(contribution, await replay.Content.ReadFromJsonAsync<SavingsContributionResponse>());
        using var duplicate = await SaveContributionAsync(client, $"{path}/contributions/{Guid.NewGuid()}", new(300m, transfer.Id));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<SavingsTransferPage>("/api/savings-goals/available-transfers"))!.Items);

        var current = (await client.GetFromJsonAsync<SavingsGoalResponse>(path))!;
        Assert.Equal("300.00", current.ReservedAmountDecimal);
        Assert.Equal("900.00", current.RemainingAmountDecimal);
        Assert.Equal(25m, current.ProgressPercent);

        var expense = Assert.Single((await RetryAsync(client, await RecordAsync(factory, workspace, charge))).Items);
        Assert.Equal(ImportItemStatus.Imported, expense.Status);
        await AssertOwnTransferConstraintAsync(factory, workspace, goal.Id, expense.TransactionId!.Value);
        using var incomeResponse = await PostAsync(client, "/api/transaction/manual-income",
            new ManualTransactionRequest(bankId, "Receita fictícia", 42m, October));
        incomeResponse.EnsureSuccessStatusCode();
        var income = (await incomeResponse.Content.ReadFromJsonAsync<AccountTransactionResponse>())!;
        await AssertOwnTransferConstraintAsync(factory, workspace, goal.Id, income.Id);
        Guid paymentBatch = await RecordAsync(factory, workspace, payment);
        Assert.Equal(ImportItemStatus.PossibleDuplicate, Assert.Single((await RetryAsync(client, paymentBatch)).Items).Status);
        using var resolution = await PostAsync(client, $"/api/imports/{paymentBatch}/items/1/resolve",
            new ResolveImportItemRequest(ImportReviewDecision.MatchExisting, transfer.Id));
        resolution.EnsureSuccessStatusCode();
        Assert.Equal(transfer.Id, Assert.Single((await RetryAsync(client, paymentBatch)).Items).TransactionId);

        using var linkedStrike = await SetStrickenAsync(client, transfer.Id, transfer.Version, true);
        Assert.Equal(HttpStatusCode.Conflict, linkedStrike.StatusCode);
        Assert.Contains("Desvincule o aporte", await linkedStrike.Content.ReadAsStringAsync());
        var contributions = (await client.GetFromJsonAsync<SavingsContributionResponse[]>($"{path}/contributions"))!;
        Assert.Equal(contribution, Assert.Single(contributions));
        var month = (await client.GetFromJsonAsync<MonthlyInsightsResponse>("/api/transaction/history/insights?month=2026-11-01"))!;
        Assert.Equal("300.00", month.ExpenseDecimal);
        Assert.Equal("0.00", month.IncomeDecimal);

        using var delete = new HttpRequestMessage(HttpMethod.Delete, $"/api/transaction/manual-transfer/{transfer.Id}");
        delete.Headers.Add("X-CSRF-Token", await TestSession.GetCsrfAsync(client));
        delete.Headers.Add("X-Transaction-Version", transfer.Version.ToString(System.Globalization.CultureInfo.InvariantCulture));
        using var blocked = await client.SendAsync(delete);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        using var corrected = await SaveContributionAsync(client, contributionPath, new(1200.01m, transfer.Id), contribution.Version);
        corrected.EnsureSuccessStatusCode();
        var updated = (await corrected.Content.ReadFromJsonAsync<SavingsContributionResponse>())!;
        var reached = (await client.GetFromJsonAsync<SavingsGoalResponse>(path))!;
        Assert.Equal(SavingsGoalStatus.Reached, reached.Status);
        Assert.Equal("1200.01", reached.ReservedAmountDecimal);
        Assert.Equal("0.00", reached.MonthlyAmountDecimal);
        Assert.Equal("0.00", reached.RemainingAmountDecimal);

        using var foreignCancellation = await CancelContributionAsync(otherClient, contributionPath, updated.Version);
        Assert.Equal(HttpStatusCode.NotFound, foreignCancellation.StatusCode);
        using var staleCancellation = await CancelContributionAsync(client, contributionPath, contribution.Version);
        Assert.Equal(HttpStatusCode.Conflict, staleCancellation.StatusCode);
        using var cancellation = await CancelContributionAsync(client, contributionPath, updated.Version);
        Assert.Equal(HttpStatusCode.NoContent, cancellation.StatusCode);
        using var repeatedCancellation = await CancelContributionAsync(client, contributionPath, updated.Version);
        Assert.Equal(HttpStatusCode.NoContent, repeatedCancellation.StatusCode);
        using var restore = await SaveContributionAsync(client, contributionPath, new(300m, transfer.Id));
        Assert.Equal(HttpStatusCode.Conflict, restore.StatusCode);

        var cancelled = Assert.Single((await client.GetFromJsonAsync<SavingsContributionResponse[]>($"{path}/contributions"))!);
        Assert.NotNull(cancelled.CancelledAt);
        Assert.Null(cancelled.Transfer);
        Assert.Equal("1200.01", cancelled.AmountDecimal);
        var reopened = (await client.GetFromJsonAsync<SavingsGoalResponse>(path))!;
        Assert.Equal("0.00", reopened.ReservedAmountDecimal);
        Assert.Equal("1200.00", reopened.RemainingAmountDecimal);
        Assert.Equal(goal.MonthlyAmountDecimal, reopened.MonthlyAmountDecimal);
        var reusable = (await client.GetFromJsonAsync<SavingsTransferPage>("/api/savings-goals/available-transfers"))!;
        Assert.Equal(transfer.Id, Assert.Single(reusable.Items).Id);
        using var deleteAfterCancellation = new HttpRequestMessage(HttpMethod.Delete, delete.RequestUri);
        deleteAfterCancellation.Headers.Add("X-CSRF-Token", await TestSession.GetCsrfAsync(client));
        deleteAfterCancellation.Headers.Add("X-Transaction-Version", transfer.Version.ToString(System.Globalization.CultureInfo.InvariantCulture));
        using var deleted = await client.SendAsync(deleteAfterCancellation);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        var stricken = (await client.GetFromJsonAsync<MonthlyHistoryResponse>("/api/transaction/history/paged?month=2026-11-01&stricken=true"))!;
        var preservedTransfer = Assert.Single(stricken.Items);
        Assert.Equal(transfer.Id, preservedTransfer.Id);
        using var restored = await SetStrickenAsync(client, transfer.Id, preservedTransfer.Version, false);
        restored.EnsureSuccessStatusCode();
    }

    private static async Task AssertOwnTransferConstraintAsync(
        WebApplicationFactory<Program> factory, Guid workspaceId, int goalId, int transactionId)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => InWorkspaceAsync(factory, workspaceId, async services =>
        {
            var db = services.GetRequiredService<AppDbContext>();
            db.SavingsContributions.Add(new SavingsContribution
            {
                WorkspaceId = workspaceId, GoalId = goalId, Id = Guid.NewGuid(),
                Amount = 300m, TransferId = transactionId, CreatedAt = DateTimeOffset.UtcNow
            });
            return await db.SaveChangesAsync();
        }));
        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, postgres.SqlState);
        Assert.Equal("FK_SavingsContributions_Transactions_OwnTransfer", postgres.ConstraintName);
    }

    private static async Task<HttpResponseMessage> CancelContributionAsync(HttpClient client, string path, Guid version)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"{path}/cancellation");
        request.Headers.Add("X-CSRF-Token", await TestSession.GetCsrfAsync(client));
        request.Headers.Add("X-Savings-Goal-Version", version.ToString());
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> EditImportedAsync(HttpClient client, int id, uint version, ImportedEntryEditRequest edit)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/transaction/{id}/imported") { Content = JsonContent.Create(edit) };
        request.Headers.Add("X-CSRF-Token", await TestSession.GetCsrfAsync(client));
        request.Headers.Add("X-Transaction-Version", version.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> SetStrickenAsync(HttpClient client, int id, uint version, bool stricken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/transaction/{id}/stricken")
        {
            Content = JsonContent.Create(new { isStricken = stricken })
        };
        request.Headers.Add("X-Transaction-Version", version.ToString());
        request.Headers.Add("X-CSRF-Token", await TestSession.GetCsrfAsync(client));
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> SaveContributionAsync(
        HttpClient client, string path, SavingsContributionRequest payload, Guid? version = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, path) { Content = JsonContent.Create(payload) };
        request.Headers.Add("X-CSRF-Token", await TestSession.GetCsrfAsync(client));
        if (version is Guid current)
        {
            request.Headers.Add("X-Savings-Goal-Version", current.ToString());
        }
        return await client.SendAsync(request);
    }

    private static async Task<byte[]> SetLegacySpreadsheetKeyAsync(IServiceProvider services, Guid workspaceId, Guid batchId,
        byte[] file, SpreadsheetMapping mapping)
    {
        byte[] legacyKey = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            Hash = SHA256.HashData(file), Extension = ".csv", Sheet = (string?)null,
            mapping.Mode,
            Accounts = mapping.Accounts.OrderBy(binding => binding.Label, StringComparer.Ordinal)
                .Select(binding => new { binding.Label, binding.AccountId, binding.Kind })
        }));
        await services.GetRequiredService<AppDbContext>().Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE "ImportBatches" SET "SpreadsheetKey" = {legacyKey} WHERE "WorkspaceId" = {workspaceId} AND "Id" = {batchId}""");
        return legacyKey;
    }

    private static string SerializeSpreadsheetMapping(SpreadsheetMapping mapping) => JsonSerializer.Serialize(new
    {
        mode = mapping.Mode.ToString(),
        accounts = mapping.Accounts.Select(binding => new { label = binding.Label, accountId = binding.AccountId, kind = binding.Kind.ToString() })
    });

    private static WebApplicationFactory<Program> CreateFactory(bool demoEnabled = false) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            string? connection = Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable);
            if (string.IsNullOrWhiteSpace(connection))
            {
                throw new InvalidOperationException($"Configure {PostgresFactAttribute.Variable} para executar os testes relacionais.");
            }
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", connection);
            builder.UseSetting("BankConnections:Profile", demoEnabled ? "Demo" : "Disabled");
        });

    private static async Task<(EoraUser, EoraUser)> CreateUsersAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = TestSession.CreateUser($"importacao-{Guid.NewGuid():N}");
        var other = TestSession.CreateUser($"isolamento-{Guid.NewGuid():N}");
        database.Users.AddRange(user, other);
        await database.SaveChangesAsync();
        return (user, other);
    }

    private static async Task<T> InWorkspaceAsync<T>(WebApplicationFactory<Program> factory, Guid workspace, Func<IServiceProvider, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(WorkspaceScope.Claim, workspace.ToString("D"))]))
        };
        try { return await action(scope.ServiceProvider); }
        finally { accessor.HttpContext = null; }
    }

    private static Task<Guid> RecordAsync(WebApplicationFactory<Program> factory, Guid workspace, params IngestionMovementInput[] inputs) =>
        InWorkspaceAsync(factory, workspace,
            services => services.GetRequiredService<IImportService>().RecordAsync(inputs[0].SourceRef, inputs, default));

    private static async Task<ImportBatchDetail> RetryAsync(HttpClient client, Guid batch)
    {
        using var response = await PostAsync(client, $"/api/imports/{batch}/retry");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ImportBatchDetail>())!;
    }

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client, string path, object? payload = null, Guid? idempotencyKey = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("X-CSRF-Token", await TestSession.GetCsrfAsync(client));
        if (idempotencyKey is Guid key) request.Headers.Add("Idempotency-Key", key.ToString());
        if (payload is not null) request.Content = JsonContent.Create(payload);
        return await client.SendAsync(request);
    }

    private static async Task<TransactionCategoryResponse> ReviewCategoryAsync(
        HttpClient client, AccountTransactionResponse entry, int? categoryId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/transaction/{entry.Id}/category")
        {
            Content = JsonContent.Create(new SetTransactionCategoryRequest(categoryId))
        };
        request.Headers.Add("X-CSRF-Token", await TestSession.GetCsrfAsync(client));
        request.Headers.Add("X-Transaction-Version", entry.Version.ToString(System.Globalization.CultureInfo.InvariantCulture));
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TransactionCategoryResponse>())!;
    }

    private static async Task<HttpResponseMessage> SendSpreadsheetAsync(HttpClient client, string action, string filename,
        byte[] file, string csrfToken, string? mapping = null, string? previewToken = null, string? sheet = null)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(file), "file", filename);
        if (mapping is not null) form.Add(new StringContent(mapping), "mapping");
        if (previewToken is not null) form.Add(new StringContent(previewToken), "previewToken");
        if (sheet is not null) form.Add(new StringContent(sheet), "sheet");
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/imports/spreadsheet/{action}") { Content = form };
        request.Headers.Add("X-CSRF-Token", csrfToken);
        return await client.SendAsync(request);
    }

    private static async Task AssertOctoberTotalsAsync(HttpClient client, string ledger, string limit)
    {
        var insights = (await client.GetFromJsonAsync<MonthlyInsightsResponse>("/api/transaction/history/insights?month=2026-10-01"))!;
        var limits = (await client.GetFromJsonAsync<CategoryLimitUsageResponse>("/api/category-limits/usage?month=2026-10-01"))!;
        Assert.Equal(ledger, insights.ExpenseDecimal);
        Assert.Equal(limit, Assert.Single(limits.Items).SpentDecimal);
    }

    private sealed class PostgresFactAttribute : FactAttribute
    {
        public const string Variable = "EORA_TEST_INGESTION_POSTGRES";

        public PostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)) &&
                !string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase))
            {
                Skip = $"Configure {Variable} para rodar a reconciliação no PostgreSQL.";
            }
        }
    }
}
