using System.Globalization;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Data.Ingestion;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Entities;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Services;
using HouseholdExpenseManager.Api.Services.Interfaces;
using HouseholdExpenseManager.Api.Validators.Ingestion;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static HouseholdExpenseManager.Api.Tests.Fixtures.IngestionTestDatabase;

namespace HouseholdExpenseManager.Api.Tests;

public sealed class IngestionAdapterContractTests
{
    private const string Spreadsheet = """
        data;descricao;valor
        05/10/2026;Mercado fictício;-83,42
        """;

    [Fact]
    public async Task TwoProvidersAndSpreadsheetPrepareIndependentReferencesForOneLedgerAccount()
    {
        DbContextOptions<AppDbContext> options = CreateOptions();
        EoraUser user = CreateUser();
        Guid workspaceId = user.Workspace.Id;
        await using AppDbContext context = CreateContext(options, workspaceId);
        context.Users.Add(user);
        await context.SaveChangesAsync();

        IAccountService accounts = new AccountService(context);
        var account = await accounts.CreateAsync(new("Conta interna fictícia"), default);
        var date = new DateOnly(2026, 10, 5);
        ITransactionService ledger = new TransactionService(context);
        var manual = await ledger.CreateManualExpenseAsync(new(account.Id, "Mercado fictício", 83.42m, date), default);

        IIngestionReferenceStore references = new EfIngestionReferenceStore(context);
        IIngestionNormalizer normalizer = new IngestionNormalizer(new IngestionMovementInputValidator(), references);
        Guid original = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
        Guid replacement = await references.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
        Guid spreadsheet = await references.CreateSourceAsync(IngestionSourceKind.SpreadsheetBatch, default);
        IngestionMovementInput[] inputs =
        [
            Adapt(original, new OriginalProviderEntry("conta-1", "evento-23", "2026-10-05", "-83.42", " Mercado fictício ")),
            Adapt(replacement, new ReplacementProviderEntry("carteira-9", "débito-71", date, 8342, "Mercado fictício")),
            AdaptSpreadsheet(spreadsheet, "conta-mapeada", Spreadsheet)
        ];

        List<IngestionReconciliationCandidate> candidates = [];
        foreach (IngestionMovementInput input in inputs)
        {
            await references.BindAccountAsync(
                input.SourceRef, input.ExternalAccountRef, account.Id, IngestionAccountKind.BankAccount, default);
            var result = await normalizer.NormalizeAsync(input, default);
            Assert.Equal(IngestionNormalizationStatus.Ready, result.Status);
            Assert.Empty(result.Issues);
            var candidate = Assert.IsType<IngestionReconciliationCandidate>(result.Candidate);
            Assert.Equal(account.Id, candidate.AccountId);
            Assert.Equal(IngestionReferenceStatus.New, candidate.ReferenceStatus);
            Assert.Equal(new DateOnly(2026, 10, 1), candidate.ConsolidationMonth);
            Assert.Equal((date, 83.42m, "BRL", "Mercado fictício", IngestionDirection.Debit),
                (candidate.Movement.MovementDate, candidate.Movement.Amount, candidate.Movement.Currency,
                 candidate.Movement.Description, candidate.Movement.Direction));
            Assert.Equal((input.SourceRef, input.ExternalAccountRef, input.ExternalMovementRef),
                (candidate.Movement.SourceRef, candidate.Movement.ExternalAccountRef, candidate.Movement.ExternalMovementRef));
            candidates.Add(candidate);
        }
        Assert.Equal(3, candidates.Select(candidate => candidate.Movement.SourceRef).Distinct().Count());
        Assert.Equal(3, candidates.Select(candidate => candidate.Movement.ExternalAccountRef).Distinct().Count());
        Assert.Equal(3, candidates.Select(candidate => candidate.Movement.ExternalMovementRef).Distinct().Count());

        await using AppDbContext replayContext = CreateContext(options, workspaceId);
        IIngestionNormalizer replayNormalizer = new IngestionNormalizer(
            new IngestionMovementInputValidator(), new EfIngestionReferenceStore(replayContext));
        foreach (IngestionReconciliationCandidate candidate in candidates)
        {
            var replay = await replayNormalizer.NormalizeAsync(candidate.Movement, default);
            Assert.Equal(IngestionNormalizationStatus.Ready, replay.Status);
            Assert.Equal(candidate with { ReferenceStatus = IngestionReferenceStatus.Existing }, replay.Candidate);
        }

        var entry = Assert.Single(await replayContext.PersonalTransactions.AsNoTracking().ToListAsync());
        Assert.Equal((manual.Id, manual.Amount, manual.Version), (entry.Id, entry.Amount, entry.Version));
    }

    private static IngestionMovementInput Adapt(Guid source, OriginalProviderEntry entry)
    {
        decimal value = decimal.Parse(entry.SignedAmount, CultureInfo.InvariantCulture);
        return new(source, entry.AccountNumber, entry.EventId,
            DateOnly.ParseExact(entry.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture), entry.Label,
            value < 0 ? IngestionDirection.Debit : IngestionDirection.Credit, Math.Abs(value), "brl");
    }

    private static IngestionMovementInput Adapt(Guid source, ReplacementProviderEntry entry)
    {
        const decimal CentsPerReal = 100m;
        return new(source, entry.WalletId, entry.DebitId, entry.BookedOn, entry.Memo, IngestionDirection.Debit,
            entry.DebitCents / CentsPerReal, "BRL");
    }

    private static IngestionMovementInput AdaptSpreadsheet(Guid source, string mappedAccount, string csv)
    {
        using var reader = new StringReader(csv);
        Assert.Equal("data;descricao;valor", reader.ReadLine());
        string[] fields = Assert.IsType<string>(reader.ReadLine()).Split(';');
        CultureInfo culture = CultureInfo.GetCultureInfo("pt-BR");
        decimal value = decimal.Parse(fields[2], culture);
        return new(source, mappedAccount, "linha-2", DateOnly.ParseExact(fields[0], "dd/MM/yyyy", culture), fields[1],
            value < 0 ? IngestionDirection.Debit : IngestionDirection.Credit, Math.Abs(value), "BRL");
    }

    private sealed record OriginalProviderEntry(
        string AccountNumber, string EventId, string Date, string SignedAmount, string Label);

    private sealed record ReplacementProviderEntry(
        string WalletId, string DebitId, DateOnly BookedOn, long DebitCents, string Memo);
}
