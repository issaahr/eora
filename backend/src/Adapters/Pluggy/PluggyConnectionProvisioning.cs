using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Enums;
using HouseholdExpenseManager.Api.Security;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal static class PluggyConnectionProvisioning
{
    internal static async Task<int> RunAsync(IServiceProvider services, string username, string externalItem)
    {
        if (!services.GetRequiredService<PluggyOptions>().Enabled || !Guid.TryParse(externalItem, out Guid itemId) ||
            itemId == Guid.Empty)
        {
            Console.Error.WriteLine("Habilite a homologação Pluggy e informe um item Sandbox válido.");
            return 1;
        }
        var database = services.GetRequiredService<AppDbContext>();
        string userKey = UserProvisioningCommand.NormalizeUsername(username);
        var workspace = await database.Users.Where(user => user.NormalizedUsername == userKey && user.IsEnabled)
            .Select(user => (Guid?)user.Workspace.Id).SingleOrDefaultAsync();
        if (workspace is null)
        {
            Console.Error.WriteLine("Provisione primeiro um usuário fictício ativo.");
            return 1;
        }
        try
        {
            DateTimeOffset now = services.GetRequiredService<TimeProvider>().GetUtcNow();
            await services.GetRequiredService<PluggyClient>().EnsureSandboxItemAsync(itemId, now, default);
            var current = await database.PluggyConnections.AsNoTracking().SingleOrDefaultAsync(item => item.ItemId == itemId);
            if (current is not null)
            {
                if (current.WorkspaceId != workspace)
                {
                    Console.Error.WriteLine("O item já pertence a outro espaço.");
                    return 1;
                }
                await database.PluggyConnections.Where(item => item.ItemId == itemId)
                    .ExecuteUpdateAsync(update => update.SetProperty(item => item.NextAttemptAt, now)
                        .SetProperty(item => item.LastSignalAt, now));
                return 0;
            }
            await using var transaction = await database.Database.BeginTransactionAsync();
            services.GetRequiredService<WorkspaceScope>().SetBackgroundWorkspace(workspace.Value);
            Guid source = await services.GetRequiredService<IIngestionReferenceStore>()
                .CreateSourceAsync(IngestionSourceKind.BankConnection, default);
            database.PluggyConnections.Add(new PluggyConnection
            {
                ItemId = itemId, SourceId = source, WorkspaceId = workspace.Value, NextAttemptAt = now
            });
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
            Console.WriteLine("Conexão Sandbox vinculada. A sincronização inicial está pendente.");
            return 0;
        }
        catch (Exception exception) when (exception is PluggyReadException or HttpRequestException or DbUpdateException
            or System.Text.Json.JsonException or OperationCanceledException)
        {
            Console.Error.WriteLine("Não foi possível confirmar e vincular o item Sandbox.");
            return 1;
        }
    }
}
