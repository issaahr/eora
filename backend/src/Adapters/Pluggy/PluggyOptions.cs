using Microsoft.AspNetCore.WebUtilities;

namespace HouseholdExpenseManager.Api.Adapters.Pluggy;

public enum BankConnectionProfile { Disabled, Demo, PluggySandbox, MeuPluggy, Pluggy }

public sealed record BankConnectionSettings(BankConnectionProfile Profile, string? OwnerUsername = null)
{
    public bool UsesWidget => Profile is BankConnectionProfile.PluggySandbox or BankConnectionProfile.Pluggy;
    public bool UsesPluggy => UsesWidget || Profile == BankConnectionProfile.MeuPluggy;

    public bool CanLinkPersonal(string? username) => Profile == BankConnectionProfile.MeuPluggy &&
        !string.IsNullOrEmpty(OwnerUsername) && string.Equals(OwnerUsername, username, StringComparison.OrdinalIgnoreCase);

    internal static BankConnectionSettings Read(IConfiguration configuration)
    {
        bool Enabled(string key) => configuration[key] is not { } value ? false :
            bool.TryParse(value, out var enabled) ? enabled :
                throw new InvalidOperationException($"Informe true ou false em {key.Replace(":", "__")}.");
        bool demo = Enabled("Demo:Enabled");
        bool pluggy = Enabled("Pluggy:Enabled");
        var configured = configuration["BankConnections:Profile"];
        if (demo && pluggy)
            throw new InvalidOperationException("Corrija Demo__Enabled e Pluggy__Enabled.");
        BankConnectionProfile legacy = demo ? BankConnectionProfile.Demo : BankConnectionProfile.Disabled;
        if (pluggy)
        {
            legacy = configuration["Pluggy:Mode"]?.Trim().ToUpperInvariant() switch
            {
                null or "SANDBOX" => BankConnectionProfile.PluggySandbox,
                "OPENFINANCE" => BankConnectionProfile.Pluggy,
                _ => throw new InvalidOperationException("Corrija Pluggy__Mode para a integração ativa.")
            };
        }
        if (configured is null) return new(legacy);
        if (!Enum.GetNames<BankConnectionProfile>().Contains(configured, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("BankConnections__Profile desconhecido.");
        var profile = Enum.Parse<BankConnectionProfile>(configured, true);
        if ((demo || pluggy) && profile != legacy)
            throw new InvalidOperationException("Confira BankConnections__Profile e remova Demo__Enabled, Pluggy__Enabled e Pluggy__Mode.");
        var owner = profile == BankConnectionProfile.MeuPluggy ? configuration["Pluggy:OwnerUsername"]?.Trim() : null;
        return new(profile, owner);
    }
}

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

    internal bool Allows(PluggyConnector connector) => ConnectorIds.Contains(connector.Id) && Profile switch
    {
        BankConnectionProfile.PluggySandbox => connector.IsSandbox,
        BankConnectionProfile.MeuPluggy => !connector.IsSandbox && connector.Id == PersonalConnectorId,
        BankConnectionProfile.Pluggy => !connector.IsSandbox && connector.Id != PersonalConnectorId &&
            (connector.IsOpenFinance ? ConfiguredRedirectUri != null : DirectConnectorIds.Contains(connector.Id)),
        _ => false
    };

    internal static PluggyOptions Read(IConfiguration configuration, BankConnectionSettings settings)
    {
        var profile = settings.Profile;
        if (!settings.UsesPluggy) return new() { Profile = profile };
        if (profile == BankConnectionProfile.MeuPluggy && string.IsNullOrWhiteSpace(settings.OwnerUsername))
            throw new InvalidOperationException("Configure Pluggy__OwnerUsername com o usuário titular desta instalação.");
        var section = configuration.GetSection("Pluggy");
        int ParseId(string? value, string key) => int.TryParse(value, out int id) ? id :
            throw new InvalidOperationException($"Configure um ID numérico em Pluggy__{key}.");
        int[] List(string key) => section.GetSection(key).GetChildren().Select(entry => ParseId(entry.Value, key)).ToArray();
        int[] direct = profile == BankConnectionProfile.Pluggy && configuration["BankConnections:Profile"] is not null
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
        if (ids.Length == 0 || ids.Any(id => id <= 0) || direct.Intersect(openFinance).Any() ||
            profile == BankConnectionProfile.Pluggy && ids.Contains(PersonalConnectorId))
            throw new InvalidOperationException("Confira os IDs de conectores permitidos em Pluggy.");
        string? redirect = settings.UsesWidget ? section["OAuthRedirectUri"]?.Trim() : null;
        if (string.IsNullOrEmpty(redirect)) redirect = null;
        if (openFinance.Length > 0 && redirect is null || redirect is not null && !IsValidRedirect(redirect))
            throw new InvalidOperationException("Configure Pluggy__OAuthRedirectUri com o retorno HTTPS da instalação.");
        string Required(string key) => !string.IsNullOrWhiteSpace(section[key]) ? section[key]! :
            throw new InvalidOperationException($"Configure Pluggy__{key}.");
        return new() { Profile = profile, ClientId = Required("ClientId"), ClientSecret = Required("ClientSecret"),
            WebhookSecret = settings.UsesWidget ? Required("WebhookSecret") : section["WebhookSecret"] ?? "",
            ConfiguredRedirectUri = redirect, ConnectorIds = ids.Distinct().ToArray(), DirectConnectorIds = direct };
    }

    private static bool IsValidRedirect(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
        !uri.IsLoopback && uri.HostNameType == UriHostNameType.Dns && string.IsNullOrEmpty(uri.UserInfo) &&
        string.IsNullOrEmpty(uri.Fragment) && !QueryHelpers.ParseQuery(uri.Query).ContainsKey(OAuthAttemptParameter);
}
