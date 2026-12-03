using Microsoft.AspNetCore.WebUtilities;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

internal enum PluggyConnectionMode { Sandbox, OpenFinance }

internal sealed class PluggyOptions
{
    public bool Enabled { get; init; }
    public string ClientId { get; init; } = "";
    public string ClientSecret { get; init; } = "";
    public string WebhookSecret { get; init; } = "";
    public int SandboxConnectorId { get; init; }
    public int[] SandboxConnectorIds { get; init; } = [];
    public int[] OpenFinanceConnectorIds { get; init; } = [];
    public PluggyConnectionMode Mode { get; init; }
    public string? OAuthRedirectUri { get; init; }
    internal const string OAuthAttemptParameter = "pluggyAttempt";
    internal string? ConfiguredRedirectUri => string.IsNullOrWhiteSpace(OAuthRedirectUri) ? null : OAuthRedirectUri.Trim();

    internal int[] ConnectorIds => Mode == PluggyConnectionMode.Sandbox
        ? SandboxConnectorIds.Append(SandboxConnectorId).Where(id => id > 0).Distinct().ToArray()
        : OpenFinanceConnectorIds;

    internal bool Allows(PluggyConnector connector) => ConnectorIds.Contains(connector.Id) &&
        (Mode == PluggyConnectionMode.Sandbox ? connector.IsSandbox : !connector.IsSandbox && connector.IsOpenFinance);

    internal static PluggyOptions Read(IConfiguration configuration)
    {
        var options = configuration.GetSection("Pluggy").Get<PluggyOptions>() ?? new();
        if (options.Enabled && (configuration.GetValue<bool>("Demo:Enabled") ||
            string.IsNullOrWhiteSpace(options.ClientId) || string.IsNullOrWhiteSpace(options.ClientSecret) ||
            string.IsNullOrWhiteSpace(options.WebhookSecret) || options.ConnectorIds.Length == 0 ||
            options.ConnectorIds.Any(id => id <= 0) || !Enum.IsDefined(options.Mode) ||
            options.ConfiguredRedirectUri is null && options.Mode == PluggyConnectionMode.OpenFinance ||
            options.ConfiguredRedirectUri is { } redirect && !IsValidRedirect(redirect)))
        {
            throw new InvalidOperationException("Configure uma aplicação Pluggy dedicada e desabilite o simulador.");
        }
        return options;
    }

    private static bool IsValidRedirect(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
        !uri.IsLoopback && uri.HostNameType == UriHostNameType.Dns && string.IsNullOrEmpty(uri.UserInfo) &&
        string.IsNullOrEmpty(uri.Fragment) && !QueryHelpers.ParseQuery(uri.Query).ContainsKey(OAuthAttemptParameter);
}
