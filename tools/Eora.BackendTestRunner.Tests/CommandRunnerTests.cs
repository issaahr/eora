using Eora.BackendTestRunner;
using Xunit;

namespace Eora.BackendTestRunner.Tests;

public sealed class CommandRunnerTests
{
    [Fact]
    public void ArgumentsWithSpacesArePassedWithoutAShell()
    {
        var arguments = new[] { "test", "diretório com espaços/projeto.csproj", "literal $(texto); & valor" };
        var start = CommandRunner.CreateStartInfo(new("dotnet", arguments), Path.GetTempPath());
        Assert.False(start.UseShellExecute);
        Assert.Equal(arguments, start.ArgumentList);
    }

    [Fact]
    public void TestConfigurationReplacesInheritedApplicationSecrets()
    {
        const string variable = "ConnectionStrings__RunnerProbe";
        string? previous = Environment.GetEnvironmentVariable(variable);
        var password = Guid.NewGuid().ToString("N");
        try
        {
            Environment.SetEnvironmentVariable(variable, password);
            var start = CommandRunner.CreateStartInfo(new("dotnet", ["test"],
                new Dictionary<string, string> { ["EORA_TEST_INGESTION_POSTGRES"] = password }), Path.GetTempPath());
            Assert.False(start.Environment.ContainsKey(variable));
            Assert.True(StringComparer.Ordinal.Equals(password, start.Environment["EORA_TEST_INGESTION_POSTGRES"]));
        }
        finally { Environment.SetEnvironmentVariable(variable, previous); }
    }

    [Theory]
    [InlineData("CUSTOMCONNSTR_")]
    [InlineData("sqlconnstr_")]
    [InlineData("SQLAZURECONNSTR_")]
    [InlineData("MYSQLCONNSTR_")]
    [InlineData("POSTGRESQLCONNSTR_")]
    [InlineData("APIHUBCONNSTR_")]
    [InlineData("DOCDBCONNSTR_")]
    [InlineData("EVENTHUBCONNSTR_")]
    [InlineData("NOTIFICATIONHUBCONNSTR_")]
    [InlineData("REDISCACHECONNSTR_")]
    [InlineData("SERVICEBUSCONNSTR_")]
    public void MigrationReceivesOnlyTheIsolatedDefaultConnection(string prefix)
    {
        string alias = prefix + "DefaultConnection";
        string? previous = Environment.GetEnvironmentVariable(alias);
        string isolated = Guid.NewGuid().ToString("N");
        try
        {
            Environment.SetEnvironmentVariable(alias, Guid.NewGuid().ToString("N"));
            var start = CommandRunner.CreateStartInfo(new("dotnet", ["run", "--", "--migrate"],
                new Dictionary<string, string> { ["ConnectionStrings__DefaultConnection"] = isolated }), Path.GetTempPath());
            Assert.False(start.Environment.ContainsKey(alias));
            Assert.True(StringComparer.Ordinal.Equals(isolated, start.Environment["ConnectionStrings__DefaultConnection"]));
        }
        finally { Environment.SetEnvironmentVariable(alias, previous); }
    }

    [Fact]
    public void ConnectionAndPasswordAreRedactedTogether()
    {
        var runner = new CommandRunner(TextWriter.Null);
        var password = Guid.NewGuid().ToString("N");
        var connection = "Host=localhost;Password=" + password;
        runner.Protect(password);
        runner.Protect(connection);
        Assert.True(runner.Redact(connection + " " + password) == "[oculto] [oculto]");
    }
}
