using HouseholdExpenseManager.Api.Configuration;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Exceptions;
using HouseholdExpenseManager.Api.Security;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal static class PluggyConnectionProvisioning
{
    internal static async Task<int> RunAsync(IServiceProvider services, string username, string externalItem)
    {
        if (services.GetRequiredService<PluggyOptions>().Profile != BankConnectionProfile.PluggySandbox || !Guid.TryParse(externalItem, out Guid itemId) ||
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
            services.GetRequiredService<WorkspaceScope>().SetBackgroundWorkspace(workspace.Value);
            await services.GetRequiredService<PluggyConnectionService>().LinkSandboxAsync(itemId, default);
            Console.WriteLine("Conexão Sandbox vinculada. A sincronização inicial está pendente.");
            return 0;
        }
        catch (Exception exception) when (exception is PluggyReadException or HttpRequestException or DbUpdateException
            or System.Text.Json.JsonException or OperationCanceledException or ImportWriteException
            or NotFoundException or ConflictException)
        {
            Console.Error.WriteLine("Não foi possível confirmar e vincular o item Sandbox.");
            return 1;
        }
    }
}
