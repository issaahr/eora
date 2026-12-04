using Eora.Api.Configuration;
using Microsoft.AspNetCore.WebUtilities;

namespace Eora.Api.Adapters.Pluggy;

internal sealed class PluggyOptions
{
    internal const int PersonalConnectorId = 200;
    internal const string OAuthAttemptParameter = "pluggyAttempt";
    internal required BankConnectionProfile Profile { get; init; }
    internal string ClientId { get; init; } = "";
    internal string ClientSecret { get; init; } = "";
    internal string WebhookSecret { get; init; } = "";
    internal string? ConfiguredRedirectUri { get; init; }
    internal int[] ConnectorIds { get; init; } = [];
    private int[] DirectConnectorIds { get; init; } = [];

    internal bool Allows(PluggyConnector connector) => Profile switch
    {
        BankConnectionProfile.PluggySandbox => connector.IsSandbox is true && ConnectorIds.Contains(connector.Id),
        BankConnectionProfile.MeuPluggy => connector.IsSandbox is false && connector.Id == PersonalConnectorId,
        BankConnectionProfile.Pluggy => connector.IsSandbox is false && connector.Id > 0 && connector.Id != PersonalConnectorId
            && AllowsRegular(connector),
        _ => false
    };

    private bool AllowsRegular(PluggyConnector connector)
    {
        if (ConnectorIds.Length == 0)
            return connector.IsOpenFinance is false || (connector.IsOpenFinance is true && ConfiguredRedirectUri != null);
        if (connector.IsOpenFinance is true)
            return ConfiguredRedirectUri != null && ConnectorIds.Contains(connector.Id) && !DirectConnectorIds.Contains(connector.Id);
        // A lista direta explícita também identifica conectores antigos que omitem isOpenFinance.
        return DirectConnectorIds.Contains(connector.Id);
    }

    internal static PluggyOptions Read(IConfiguration configuration, BankConnectionSettings settings)
    {
        var profile = settings.Profile;
        if (!settings.UsesPluggy) return new() { Profile = profile };
        if (profile == BankConnectionProfile.MeuPluggy && string.IsNullOrWhiteSpace(settings.OwnerUsername))
            throw new BankConfigurationException("Configure Pluggy__OwnerUsername com o usuário titular desta instalação.");
        var section = configuration.GetSection("Pluggy");
        int ParseId(string? value, string key) => int.TryParse(value, out int id) ? id :
            throw new BankConfigurationException($"Configure um ID numérico em Pluggy__{key}.");
        int[] List(string key) => section.GetSection(key).GetChildren().Select(entry => ParseId(entry.Value, key)).ToArray();
        int[] direct = profile == BankConnectionProfile.Pluggy
            ? List("RegularConnectorIds") : [];
        int[] openFinance = profile == BankConnectionProfile.Pluggy ? List("OpenFinanceConnectorIds") : [];
        int singular = profile == BankConnectionProfile.PluggySandbox && section["SandboxConnectorId"] is { } configuredId
            ? ParseId(configuredId, "SandboxConnectorId") : 0;
        int[] ids = profile switch
        {
            BankConnectionProfile.PluggySandbox => [.. List("SandboxConnectorIds"), .. singular == 0 ? Array.Empty<int>() : [singular]],
            BankConnectionProfile.Pluggy => [.. openFinance, .. direct],
            _ => [PersonalConnectorId]
        };
        if (profile == BankConnectionProfile.PluggySandbox && ids.Length == 0)
            throw new BankConfigurationException("Configure Pluggy__SandboxConnectorIds ou Pluggy__SandboxConnectorId.");
        if (ids.Any(id => id <= 0))
            throw new BankConfigurationException("Os IDs de conectores do perfil devem ser positivos.");
        if (direct.Intersect(openFinance).Any())
            throw new BankConfigurationException("Confira os IDs repetidos entre Pluggy__RegularConnectorIds e Pluggy__OpenFinanceConnectorIds.");
        if (profile == BankConnectionProfile.Pluggy && ids.Contains(PersonalConnectorId))
            throw new BankConfigurationException("O conector pessoal exige o perfil MeuPluggy.");
        string? redirect = settings.UsesWidget ? section["OAuthRedirectUri"]?.Trim() : null;
        if (string.IsNullOrEmpty(redirect)) redirect = null;
        if (openFinance.Length > 0 && redirect is null || redirect is not null && !IsValidRedirect(redirect))
            throw new BankConfigurationException("Configure Pluggy__OAuthRedirectUri com o retorno HTTPS da instalação.");
        string Required(string key) => !string.IsNullOrWhiteSpace(section[key]) ? section[key]! :
            throw new BankConfigurationException($"Configure Pluggy__{key}.");
        return new() { Profile = profile, ClientId = Required("ClientId"), ClientSecret = Required("ClientSecret"),
            WebhookSecret = settings.UsesWidget ? Required("WebhookSecret") : section["WebhookSecret"] ?? "",
            ConfiguredRedirectUri = redirect, ConnectorIds = ids.Distinct().ToArray(), DirectConnectorIds = direct };
    }

    private static bool IsValidRedirect(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
        !uri.IsLoopback && uri.HostNameType == UriHostNameType.Dns && string.IsNullOrEmpty(uri.UserInfo) &&
        string.IsNullOrEmpty(uri.Fragment) && !QueryHelpers.ParseQuery(uri.Query).ContainsKey(OAuthAttemptParameter);
}
