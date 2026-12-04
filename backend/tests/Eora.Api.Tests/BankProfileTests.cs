using Eora.Api.Configuration;
using Eora.Api.Adapters.Pluggy;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Eora.Api.Tests;

public sealed class BankProfileTests
{
    [Fact]
    public void RegularCatalogRequiresVerifiedChannelAndRedirectForOpenFinance()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["BankConnections:Profile"] = "Pluggy";
        foreach (var key in new[] { "ClientId", "ClientSecret", "WebhookSecret" })
            config["Pluggy:" + key] = Guid.NewGuid().ToString("N");
        var settings = BankConnectionSettings.Read(config);
        var catalog = PluggyOptions.Read(config, settings);
        Assert.Empty(catalog.ConnectorIds);
        Assert.True(catalog.Allows(new(901, false, false)));
        Assert.False(catalog.Allows(new(901, true, false)));
        Assert.False(catalog.Allows(new(901, null, false)));
        Assert.False(catalog.Allows(new(901, false, null)));
        Assert.False(catalog.Allows(new(PluggyOptions.PersonalConnectorId, false, false)));
        Assert.False(catalog.Allows(new(901, false, true)));
        config["Pluggy:OAuthRedirectUri"] = "https://fixture.example.test/imports";
        Assert.True(PluggyOptions.Read(config, settings).Allows(new(901, false, true)));
    }

    [Fact]
    public void RegulatedAllowlistRequiresHttpsAndRejectsOtherRealAndSandboxConnectors()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["BankConnections:Profile"] = "Pluggy";
        foreach (var key in new[] { "ClientId", "ClientSecret", "WebhookSecret" })
            config["Pluggy:" + key] = Guid.NewGuid().ToString("N");
        config["Pluggy:OpenFinanceConnectorIds:0"] = "901";
        var settings = BankConnectionSettings.Read(config);
        Assert.Throws<BankConfigurationException>(() => PluggyOptions.Read(config, settings));
        config["Pluggy:OAuthRedirectUri"] = "https://fixture.example.test/imports";
        var regulated = PluggyOptions.Read(config, settings);
        Assert.True(regulated.Allows(new(901, false, true)));
        Assert.False(regulated.Allows(new(901, true, true)));
        Assert.False(regulated.Allows(new(901, false, false)));
        Assert.False(regulated.Allows(new(902, false, false)));
        config["Pluggy:RegularConnectorIds:0"] = "902";
        Assert.True(PluggyOptions.Read(config, BankConnectionSettings.Read(config)).Allows(new(902, false)));
    }

    [Theory]
    [InlineData(null, BankConnectionProfile.Disabled)]
    [InlineData("Disabled", BankConnectionProfile.Disabled)]
    [InlineData("Demo", BankConnectionProfile.Demo)]
    [InlineData("PluggySandbox", BankConnectionProfile.PluggySandbox)]
    [InlineData("MeuPluggy", BankConnectionProfile.MeuPluggy)]
    [InlineData("Pluggy", BankConnectionProfile.Pluggy)]
    [InlineData("unexpected", null)]
    [InlineData("1", null)]
    public void ResolvesExplicitProfile(string? profile, BankConnectionProfile? expected)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        if (profile is not null) config["BankConnections:Profile"] = profile;
        if (expected.HasValue) Assert.Equal(expected.Value, BankConnectionSettings.Read(config).Profile);
        else Assert.Throws<BankConfigurationException>(() => BankConnectionSettings.Read(config));
    }
}
