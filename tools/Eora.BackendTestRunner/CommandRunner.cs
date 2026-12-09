using System.Diagnostics;
using System.Text;

namespace Eora.BackendTestRunner;

internal sealed record Command(string File, IReadOnlyList<string> Arguments,
    IReadOnlyDictionary<string, string>? Environment = null, bool ShowOutput = false);
internal sealed record CommandResult(int ExitCode, string Output, string Error = "");

internal interface ICommandRunner
{
    void Protect(string value);
    Task<CommandResult> RunAsync(Command command, string directory, CancellationToken cancellation);
}

internal sealed class CommandRunner(TextWriter output) : ICommandRunner
{
    private readonly List<string> secrets = [];
    private static readonly string[] ConfigurationPrefixes =
    [
        // O provedor de ambiente do .NET também mapeia esses aliases para ConnectionStrings.
        "ConnectionStrings", "CUSTOMCONNSTR_", "SQLCONNSTR_", "SQLAZURECONNSTR_", "MYSQLCONNSTR_",
        "POSTGRESQLCONNSTR_", "APIHUBCONNSTR_", "DOCDBCONNSTR_", "EVENTHUBCONNSTR_",
        "NOTIFICATIONHUBCONNSTR_", "REDISCACHECONNSTR_", "SERVICEBUSCONNSTR_",
        "Pluggy", "BankConnections", "Security", "ASPNETCORE_", "DOTNET_ENVIRONMENT", "EORA_TEST_", "POSTGRES_"
    ];

    public void Protect(string value) => secrets.Add(value);

    internal string Redact(string value)
    {
        foreach (var secret in secrets.OrderByDescending(value => value.Length))
            value = value.Replace(secret, "[oculto]", StringComparison.Ordinal);
        return value;
    }

    public async Task<CommandResult> RunAsync(Command command, string directory, CancellationToken cancellation)
    {
        using var process = new Process { StartInfo = CreateStartInfo(command, directory) };
        process.Start();
        var standardOutput = ReadAsync(process.StandardOutput);
        var standardError = ReadAsync(process.StandardError);
        try
        {
            await process.WaitForExitAsync(cancellation);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None);
            await Task.WhenAll(standardOutput, standardError);
            throw;
        }
        return new(process.ExitCode, await standardOutput, await standardError);

        async Task<string> ReadAsync(StreamReader stream)
        {
            var buffer = new StringBuilder();
            while (await stream.ReadLineAsync() is { } line)
            {
                var safe = Redact(line);
                buffer.AppendLine(safe);
                if (command.ShowOutput) output.WriteLine(safe);
            }
            return buffer.ToString();
        }
    }

    internal static ProcessStartInfo CreateStartInfo(Command command, string directory)
    {
        var start = new ProcessStartInfo(command.File)
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var argument in command.Arguments) start.ArgumentList.Add(argument);
        // A suíte recebe somente sua própria configuração de aplicação, nunca a conexão pessoal do terminal.
        foreach (var name in start.Environment.Keys.ToArray())
            if (ConfigurationPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                start.Environment.Remove(name);
        if (command.Environment is not null)
            foreach (var (name, value) in command.Environment) start.Environment[name] = value;

        return start;
    }
}
