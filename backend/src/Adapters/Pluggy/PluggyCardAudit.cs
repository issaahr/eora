using System.Text.Json;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.DTOs.Ingestion;
using HouseholdExpenseManager.Api.Enums;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal static class PluggyCardAudit
{
    internal static async Task RunAsync(IServiceProvider services)
    {
        var database = services.GetRequiredService<AppDbContext>();
        var client = services.GetRequiredService<PluggyClient>();
        var options = services.GetRequiredService<PluggyOptions>();
        // Consulte apenas colunas anteriores à migration para permitir o diagnóstico antes da atualização.
        var query = database.PluggyConnections.AsNoTracking();
        var migrated = (await database.Database.GetAppliedMigrationsAsync()).Contains("20261203023850_IdentifyBankConnections");
        if (migrated) query = query.Where(c => c.Profile == options.Profile);
        var sources = await query
            .Where(c => c.ConnectorId.HasValue && options.ConnectorIds.Contains(c.ConnectorId.Value))
            .Select(c => new { c.ItemId, c.SourceId, c.WorkspaceId }).ToListAsync();
        foreach (var source in sources)
        {
            var pending = await database.ImportBatchItems.Where(i => i.WorkspaceId == source.WorkspaceId &&
                i.Batch.SourceId == source.SourceId && i.Status == ImportItemStatus.NeedsReview)
                .Select(i => i.Payload).ToListAsync();
            var wanted = pending.Select(p => JsonSerializer.Deserialize<IngestionMovementInput>(p)!)
                .Select(m => (m.ExternalAccountRef, m.ExternalMovementRef)).ToHashSet();
            Dictionary<string, int> counts = new() { ["pendentesDistintos"] = wanted.Count };
            void Count(string key, bool present = true)
            {
                counts.TryAdd(key, 0);
                if (present) counts[key]++;
            }
            try
            {
                var item = await client.ReadAllowedItemAsync(source.ItemId, default);
                await foreach (var account in client.ReadAccountsAsync(item.Id, default))
                {
                    if (account.ItemId != item.Id) throw new PluggyReadException();
                    var kind = PluggyWireValues.ParseAccountKind(account.Type, account.Subtype);
                    if (kind != IngestionAccountKind.CreditCard) continue;
                    var cycles = await client.ReadCyclesAsync(account.Id, default);
                    await foreach (var page in client.ReadTransactionsAsync(account.Id, null, default))
                    foreach (var raw in page)
                    {
                        if (!wanted.Remove((account.Id.ToString("D"), raw.Id.ToString("D")))) continue;
                        var mapped = PluggyMovementMapper.Map(source.SourceId, account, kind, raw, cycles, item.Connector!);
                        Count("reobservados"); Count("comOperationType", raw.OperationType != null);
                        Count("tipoCredito", PluggyWireValues.ParseDirection(raw.Type) == IngestionDirection.Credit);
                        Count("tipoDebito", PluggyWireValues.ParseDirection(raw.Type) == IngestionDirection.Debit);
                        Count("negativos", raw.Amount < 0); Count("positivos", raw.Amount > 0);
                        var metadata = raw.CreditCardMetadata;
                        Count("comBillId", metadata?.BillId != null); Count("comPostagem", metadata?.BillPostDate != null);
                        Count("comPrevisao", (raw.BillForecastDate ?? metadata?.BillForecastDate) != null);
                        Count("comParcela", metadata?.InstallmentNumber != null); Count("comCategoria", raw.Category != null);
                        Count("comDataCompra", metadata?.PurchaseDate != null);
                        Count(mapped.OperationHint?.ToString() ?? "confirmarNatureza");
                        Count("mesConfirmado", mapped.Card?.BillingStatus == IngestionBillingStatus.Confirmed);
                        Count("mesSugerido", mapped.Card?.BillingStatus == IngestionBillingStatus.Forecast);
                        Count("escolherMes", mapped.Card?.BillingStatus == IngestionBillingStatus.Unknown);
                    }
                }
                counts["naoReobservados"] = wanted.Count;
                Console.WriteLine(JsonSerializer.Serialize(counts));
            }
            catch (Exception error) when (error is HttpRequestException or PluggyReadException or JsonException or OperationCanceledException)
            {
                Console.Error.WriteLine("Não foi possível concluir a consulta de uma origem Sandbox.");
                Environment.ExitCode = 1;
            }
        }
    }
}
