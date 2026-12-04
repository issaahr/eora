namespace Eora.Api.Configuration;

public enum BankConnectionProfile { Disabled, Demo, PluggySandbox, MeuPluggy, Pluggy }

public sealed record BankConnectionSettings(BankConnectionProfile Profile, string? OwnerUsername = null, bool ConfigurationUnavailable = false)
{
    public bool UsesWidget => Profile is BankConnectionProfile.PluggySandbox or BankConnectionProfile.Pluggy;
    public bool UsesPluggy => UsesWidget || Profile == BankConnectionProfile.MeuPluggy;

    public bool CanLinkPersonal(string? username) => Profile == BankConnectionProfile.MeuPluggy &&
        !string.IsNullOrEmpty(OwnerUsername) && string.Equals(OwnerUsername, username, StringComparison.OrdinalIgnoreCase);

    internal static BankConnectionSettings Read(IConfiguration configuration)
    {
        var configured = configuration["BankConnections:Profile"];
        if (configured is null) return new(BankConnectionProfile.Disabled);
        if (!Enum.GetNames<BankConnectionProfile>().Contains(configured, StringComparer.OrdinalIgnoreCase))
            throw new BankConfigurationException("BankConnections__Profile desconhecido.");
        var profile = Enum.Parse<BankConnectionProfile>(configured, true);
        var owner = profile == BankConnectionProfile.MeuPluggy ? configuration["Pluggy:OwnerUsername"]?.Trim() : null;
        return new(profile, owner);
    }
}
