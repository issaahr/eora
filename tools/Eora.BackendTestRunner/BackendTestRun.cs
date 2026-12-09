using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;

namespace Eora.BackendTestRunner;

internal sealed class BackendTestRun(ICommandRunner commands, TextWriter output, string? summaryFile = null)
{
    internal const string OwnerLabel = "eora.test-backend.run";
    private const string Database = "eora_test";
    private const string User = "eora_test";
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(30);

    public async Task<int> RunAsync(string root, CancellationToken cancellation)
    {
        var run = Guid.NewGuid().ToString("N");
        var name = "eora-test-backend-" + run;
        DirectoryInfo? temporary = null;
        bool creationAttempted = false;
        int exitCode = 0;
        try
        {
            root = Path.GetFullPath(root);
            foreach (var project in new[] { "backend/src/Eora.Api.csproj", "backend/tests/Eora.Api.Tests/Eora.Api.Tests.csproj" })
                if (!File.Exists(Path.Combine(root, project))) throw new InvalidOperationException("Raiz do repositório inválida.");
            await RequiredAsync(new("docker", ["info", "--format", "{{.ServerVersion}}"]), root, cancellation, CommandTimeout);

            temporary = Directory.CreateTempSubdirectory(name + "-");
            var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            commands.Protect(password);
            output.WriteLine($"Preparando PostgreSQL isolado: {name}");
            creationAttempted = true;
            await RequiredAsync(new("docker", ["run", "--detach", "--name", name,
                "--label", OwnerLabel + "=" + run, "--publish", "127.0.0.1::5432",
                "--env", "POSTGRES_PASSWORD", "--env", "POSTGRES_USER=" + User,
                "--env", "POSTGRES_DB=" + Database, "postgres:16-alpine"],
                new Dictionary<string, string> { ["POSTGRES_PASSWORD"] = password }), root, cancellation, TimeSpan.FromMinutes(3));
            await WaitForDatabaseAsync(name, root, cancellation);
            var address = await RequiredAsync(new("docker", ["port", name, "5432/tcp"]), root, cancellation, CommandTimeout);
            const string loopback = "127.0.0.1:";
            var endpoint = address.Output.Trim();
            if (!endpoint.StartsWith(loopback, StringComparison.Ordinal) ||
                !int.TryParse(endpoint[loopback.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out int port) || port is < 1 or > 65535)
                throw new InvalidOperationException("Docker não retornou uma porta exclusiva em loopback.");

            var connection = $"Host=127.0.0.1;Port={port};Database={Database};Username={User};Password={password}";
            commands.Protect(connection);
            var environment = new Dictionary<string, string>
            {
                ["ConnectionStrings__DefaultConnection"] = connection,
                ["EORA_TEST_INGESTION_POSTGRES"] = connection,
                ["ASPNETCORE_ENVIRONMENT"] = "Production",
                ["BankConnections__Profile"] = "Disabled",
                ["Security__DataProtectionKeyPath"] = Path.Combine(temporary.FullName, "keys")
            };
            output.WriteLine("Aplicando migrations no banco descartável…");
            await RequiredAsync(new("dotnet", ["run", "--project", "backend/src", "--configuration", "Release",
                "--no-launch-profile", "--", "--migrate"], environment, ShowOutput: true), root, cancellation, TimeSpan.FromMinutes(5));
            output.WriteLine("Executando todos os testes do backend em Release…");
            var result = await commands.RunAsync(new("dotnet", ["test", "backend/tests/Eora.Api.Tests/Eora.Api.Tests.csproj",
                "--configuration", "Release", "--logger", "trx;LogFileName=backend.trx", "--results-directory", temporary.FullName],
                environment, ShowOutput: true), root, cancellation);
            exitCode = result.ExitCode;
            var report = BackendTestReport.Read(Path.Combine(temporary.FullName, "backend.trx"));
            report.WriteSummary(output);
            if (exitCode != 0) throw new InvalidOperationException($"dotnet test terminou com código {exitCode}.");
            report.RequireCompleteRun();
            await report.WriteGitHubSummaryAsync(summaryFile, cancellation);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            output.WriteLine("Execução cancelada; removendo os recursos de teste…");
            exitCode = 130;
        }
        catch (Exception error)
        {
            output.WriteLine($"Falha na execução do backend: {error.Message}");
            if (exitCode == 0) exitCode = 1;
        }
        finally
        {
            // A limpeza tem seu próprio prazo e não reutiliza o token já cancelado pelo terminal.
            using var cleanup = new CancellationTokenSource(CommandTimeout);
            if (creationAttempted)
            {
                try
                {
                    var owned = await RequiredAsync(new("docker", ["ps", "--all", "--filter", "label=" + OwnerLabel + "=" + run,
                        "--format", "{{.ID}}"]), root, cleanup.Token, CommandTimeout);
                    foreach (var id in owned.Output.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                        await RequiredAsync(new("docker", ["rm", "--force", "--volumes", id]), root, cleanup.Token, CommandTimeout);
                }
                catch (Exception error)
                {
                    output.WriteLine($"Não foi possível concluir a limpeza de {name}: {error.Message}");
                    if (exitCode == 0) exitCode = 1;
                }
            }
            if (temporary is not null)
            {
                try { temporary.Delete(recursive: true); }
                catch (Exception error)
                {
                    output.WriteLine($"Não foi possível remover o diretório temporário {temporary.FullName}: {error.Message}");
                    if (exitCode == 0) exitCode = 1;
                }
            }
            if (exitCode == 0) output.WriteLine("Suíte completa aprovada; contêiner, dados e relatórios temporários removidos.");
        }
        return exitCode;
    }

    private async Task WaitForDatabaseAsync(string name, string root, CancellationToken cancellation)
    {
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < TimeSpan.FromSeconds(60))
        {
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            attempt.CancelAfter(CommandTimeout);
            var result = await commands.RunAsync(new("docker", ["exec", name, "pg_isready", "-h", "127.0.0.1", "-U", User, "-d", Database, "-q"]), root, attempt.Token);
            if (result.ExitCode == 0) return;
            await Task.Delay(TimeSpan.FromSeconds(1), cancellation);
        }
        throw new InvalidOperationException("PostgreSQL não ficou pronto em 60 segundos.");
    }

    private async Task<CommandResult> RequiredAsync(Command command, string root, CancellationToken cancellation, TimeSpan timeout)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(timeout);
        CommandResult result;
        try { result = await commands.RunAsync(command, root, deadline.Token); }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new TimeoutException($"A etapa {command.File} excedeu o prazo de {timeout.TotalSeconds:0} segundos.");
        }
        if (result.ExitCode != 0)
            throw new InvalidOperationException($"{command.File} terminou com código {result.ExitCode}. " +
                (command.ShowOutput ? "Confira a saída acima." : result.Error.Trim()));
        return result;
    }
}
