using System.Data.Common;
using Eora.Api.Data;
using Eora.Api.DTOs.Ingestion;
using Eora.Api.Enums;
using Eora.Api.Services.Interfaces;
using Eora.Api.Tests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Eora.Api.Tests;

public sealed partial class ImportReconciliationTests
{
    [PostgresFact]
    public async Task CardBatchDetailReadsReferencesAndTransactionsInBulk()
    {
        var counter = new QueryCounter();
        using var factory = CreateFactory().WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(counter))));
        var (owner, _) = await CreateUsersAsync(factory);
        var workspace = owner.Workspace.Id;
        var counts = await InWorkspaceAsync(factory, workspace, async services =>
        {
            var account = await services.GetRequiredService<IAccountService>().CreateAsync(
                new("Cartão fictício", IngestionAccountKind.CreditCard), default);
            var refs = services.GetRequiredService<IIngestionReferenceStore>();
            var source = await refs.CreateSourceAsync(IngestionSourceKind.BankConnection, default);
            await refs.BindAccountAsync(source, "cartao", account.Id, IngestionAccountKind.CreditCard, default);
            var imports = services.GetRequiredService<IImportService>();
            List<int> measurements = [];
            foreach (int size in new[] { 1, 20, 100 })
            {
                var movements = Enumerable.Range(1, size).Select(i => new IngestionMovementInput(source, "cartao",
                    $"compra-{size}-{i}", October, $"Compra {i}", IngestionDirection.Debit, size * 100 + i, "BRL",
                    OperationHint: IngestionOperationHint.CardCharge, Card: new(IngestionBillingStatus.Forecast,
                        ForecastBillingMonth: November, ForecastEvidence: BillingForecastEvidence.StatementPostingDate,
                        ForecastRuleVersion: 1))).ToArray();
                var batch = await imports.RecordAsync(source, movements, default);
                await imports.ProcessAsync(batch, default);
                int before = counter.Reads;
                var detail = await imports.GetAsync(batch, default);
                measurements.Add(counter.Reads - before);
                Assert.Equal(size, detail.Items.Count);
                Assert.All(detail.Items, item => Assert.Equal(November, item.BillingMonthReview?.Month));
            }
            return measurements;
        });
        Console.WriteLine($"Consultas SQL para 1, 20 e 100 compras: {string.Join(", ", counts)}");
        Assert.All(counts, count => Assert.InRange(count, 1, 2));
    }

    private sealed class QueryCounter : DbCommandInterceptor
    {
        private int reads;
        public int Reads => Volatile.Read(ref reads);

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref reads);
            return ValueTask.FromResult(result);
        }
    }
}
