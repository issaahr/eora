using HouseholdExpenseManager.Api.Configuration;
using HouseholdExpenseManager.Api.Adapters.Pluggy;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Data.Ingestion;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Rules;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Adapters.Demo;

/// <summary>Produz dois ciclos fictícios pelo fluxo normal de ingestão.</summary>
public sealed class DemoBankSync(
    BankConnectionSettings settings, AppDbContext database, IAccountService accounts,
    IIngestionReferenceStore references, IImportService imports, TimeProvider clock)
{
    private static readonly TimeZoneInfo Fortaleza = TimeZoneInfo.FindSystemTimeZoneById("America/Fortaleza");
    private const string Bank = "demo-banco";
    private const string Card = "demo-cartao";

    /// <summary>Informa se a demonstração está habilitada nesta instalação.</summary>
    public bool IsEnabled => settings.Profile == BankConnectionProfile.Demo;

    /// <summary>Executa um dos dois ciclos fictícios no espaço autenticado.</summary>
    /// <param name="cycle">Ciclo inicial ou atualização.</param>
    /// <param name="cancellationToken">Sinal de cancelamento da execução.</param>
    /// <returns>Lote processado pela reconciliação normal.</returns>
    public async Task<ImportBatchDetail> RunAsync(int cycle, CancellationToken cancellationToken)
    {
        if (!IsEnabled) throw new NotFoundException("A demonstração está indisponível.");
        if (cycle is not (1 or 2)) throw new BusinessException("Selecione o ciclo inicial ou de atualização.");

        Guid workspace = database.WorkspaceId;
        Guid source = workspace;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Fortaleza).DateTime);
        var month = new DateOnly(today.Year, today.Month, 1);
        string key = FormattableString.Invariant($"demo:{workspace:D}:{month:yyyy-MM}:{cycle}");
        var batch = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0, 16));
        await using (var transaction = await database.Database.BeginTransactionAsync(cancellationToken))
        {
            await database.Database.ExecuteSqlInterpolatedAsync(
                $"""SELECT "Id" FROM "PersonalWorkspaces" WHERE "Id" = {workspace} FOR NO KEY UPDATE""",
                cancellationToken);
            if (!await references.SourceExistsAsync(source, cancellationToken))
            {
                database.IngestionSources.Add(new IngestionSource
                {
                    Id = source, WorkspaceId = workspace, Kind = IngestionSourceKind.BankConnection
                });
                await database.SaveChangesAsync(cancellationToken);
            }

            await BindAccountAsync(source, Bank, "Conta bancária fictícia", IngestionAccountKind.BankAccount, cancellationToken);
            await BindAccountAsync(source, Card, "Cartão fictício", IngestionAccountKind.CreditCard, cancellationToken);
            if (!await database.ImportBatches.AnyAsync(item => item.WorkspaceId == workspace && item.Id == batch, cancellationToken))
            {
                await imports.RecordAsync(source, BuildCycle(source, month, cycle), cancellationToken, batch);
            }
            await transaction.CommitAsync(cancellationToken);
        }
        database.ChangeTracker.Clear();

        return await imports.ProcessAsync(batch, cancellationToken);
    }

    private async Task BindAccountAsync(Guid source, string reference, string name, IngestionAccountKind kind,
        CancellationToken cancellationToken)
    {
        if (await references.ResolveAccountAsync(source, reference, cancellationToken) is not null) return;
        var account = await accounts.CreateAsync(new(name, kind), cancellationToken);
        await references.BindAccountAsync(source, reference, account.Id, kind, cancellationToken);
    }

    private static IReadOnlyList<IngestionMovementInput> BuildCycle(Guid source, DateOnly month, int cycle)
    {
        string period = month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        DateOnly dueDate = month.AddDays(14);
        DateOnly nextMonth = month.AddMonths(1);
        DateOnly nextDueDate = nextMonth.AddDays(14);
        string installment = $"{period}-parcela";
        var forecast = cycle == 1;
        const string currency = IngestionMovementRules.LedgerCurrency;
        return
        [
            new(source, Bank, $"{period}-salario", month, "Salário fictício", IngestionDirection.Credit, 2500m, currency),
            new(source, Bank, $"{period}-mercado", month.AddDays(3), "Mercado fictício",
                IngestionDirection.Debit, forecast ? 83.42m : 90.42m, currency, SuggestedCategory: "Mercado"),
            new(source, Card, forecast ? $"{period}-compra" : $"{period}-compra-atualizada", month.AddDays(5),
                "Compra à vista fictícia", IngestionDirection.Debit, 45.25m, currency,
                OperationHint: IngestionOperationHint.CardCharge,
                Card: new(IngestionBillingStatus.Confirmed, BillingDueDate: dueDate)),
            new(source, Card, installment, month.AddDays(7), "Parcela fictícia", IngestionDirection.Debit, 120.90m, currency,
                OperationHint: IngestionOperationHint.CardCharge,
                Card: forecast
                    ? new(IngestionBillingStatus.Forecast, InstallmentNumber: 2, TotalInstallments: 3, ForecastBillingMonth: nextMonth)
                    : new(IngestionBillingStatus.Confirmed, InstallmentNumber: 2, TotalInstallments: 3, BillingDueDate: nextDueDate)),
            new(source, Card, $"{period}-pagamento", nextDueDate, "Pagamento de fatura fictícia", IngestionDirection.Credit,
                120.90m, currency, OperationHint: IngestionOperationHint.CardBillPayment,
                BillPayment: new(Bank, nextDueDate, [installment]))
        ];
    }
}
