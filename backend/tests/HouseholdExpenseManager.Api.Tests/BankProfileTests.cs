using HouseholdExpenseManager.Api.Adapters.Pluggy;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace HouseholdExpenseManager.Api.Tests;

public sealed class BankProfileTests
{
    [Theory]
    [InlineData(null, null, null, null, BankConnectionProfile.Disabled)]
    [InlineData(null, "false", "false", "Sandbox", BankConnectionProfile.Disabled)]
    [InlineData(null, "true", "false", null, BankConnectionProfile.Demo)]
    [InlineData(null, null, "true", null, BankConnectionProfile.PluggySandbox)]
    [InlineData(null, null, "true", "Sandbox", BankConnectionProfile.PluggySandbox)]
    [InlineData(null, null, "true", "OpenFinance", BankConnectionProfile.Pluggy)]
    [InlineData("Demo", null, "false", "Sandbox", BankConnectionProfile.Demo)]
    [InlineData("MeuPluggy", "false", "false", "Sandbox", BankConnectionProfile.MeuPluggy)]
    [InlineData("Disabled", "true", null, null, null)]
    [InlineData("Pluggy", null, "true", "Sandbox", null)]
    [InlineData(null, "true", "true", null, null)]
    [InlineData(null, null, "true", "incorrect", null)]
    [InlineData("unexpected", null, null, null, null)]
    [InlineData("1", null, null, null, null)]
    public void ResolvesOnlyCompatibleConfiguration(string? profile, string? demo, string? enabled,
        string? mode, BankConnectionProfile? expected)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["BankConnections:Profile"] = profile, ["Demo:Enabled"] = demo, ["Pluggy:Enabled"] = enabled,
            ["Pluggy:Mode"] = mode
        }).Build();
        if (expected.HasValue) Assert.Equal(expected.Value, BankConnectionSettings.Read(config).Profile);
        else Assert.Throws<InvalidOperationException>(() => BankConnectionSettings.Read(config));
    }
}
