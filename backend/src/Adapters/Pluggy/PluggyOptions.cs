namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal sealed class PluggyOptions
{
    public bool Enabled { get; init; }
    public string ClientId { get; init; } = "";
    public string ClientSecret { get; init; } = "";
    public string WebhookSecret { get; init; } = "";
    public int SandboxConnectorId { get; init; }

    internal static PluggyOptions Read(IConfiguration configuration)
    {
        var options = configuration.GetSection("Pluggy").Get<PluggyOptions>() ?? new();
        if (options.Enabled && (configuration.GetValue<bool>("Demo:Enabled") ||
            string.IsNullOrWhiteSpace(options.ClientId) || string.IsNullOrWhiteSpace(options.ClientSecret) ||
            string.IsNullOrWhiteSpace(options.WebhookSecret) || options.SandboxConnectorId <= 0))
        {
            throw new InvalidOperationException("Configure uma aplicação Pluggy Sandbox dedicada e desabilite o simulador.");
        }
        return options;
    }
}
