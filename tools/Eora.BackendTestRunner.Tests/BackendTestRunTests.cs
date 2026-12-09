using Eora.BackendTestRunner;
using Xunit;

namespace Eora.BackendTestRunner.Tests;

public sealed class BackendTestRunTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("eora-runner-check-");

    public BackendTestRunTests()
    {
        foreach (var project in new[] { "backend/src/Eora.Api.csproj", "backend/tests/Eora.Api.Tests/Eora.Api.Tests.csproj" })
        {
            var file = Path.Combine(root.FullName, project);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "<Project />");
        }
    }

    [Fact]
    public async Task SuccessfulRunUsesAnIsolatedDatabaseAndRemovesItsReports()
    {
        var commands = new FakeCommands();
        using var log = new StringWriter();
        Assert.Equal(0, await new BackendTestRun(commands, log).RunAsync(root.FullName, default));
        Assert.True(commands.Removed);
        Assert.False(Directory.Exists(commands.ResultsDirectory));
        var start = Assert.Single(commands.Calls, command => command.Arguments.FirstOrDefault() == "run" && command.File == "docker");
        Assert.Contains("127.0.0.1::5432", start.Arguments);
        Assert.Contains("POSTGRES_PASSWORD", start.Arguments);
        var migrations = Assert.Single(commands.Calls, command => command.File == "dotnet" && command.Arguments.Contains("--migrate"));
        var tests = Assert.Single(commands.Calls, command => command.File == "dotnet" && command.Arguments[0] == "test");
        Assert.True(StringComparer.Ordinal.Equals(migrations.Environment!["ConnectionStrings__DefaultConnection"],
            tests.Environment!["EORA_TEST_INGESTION_POSTGRES"]));
        Assert.DoesNotContain("--filter", tests.Arguments);
        var owner = start.Arguments.Single(value => value.StartsWith(BackendTestRun.OwnerLabel + "=", StringComparison.Ordinal));
        Assert.Contains(commands.Calls, command => command.Arguments.Contains("label=" + owner));
        Assert.False(log.ToString().Contains(commands.Password!, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("creation")]
    [InlineData("migration")]
    [InlineData("tests")]
    [InlineData("skipped")]
    [InlineData("cleanup")]
    public async Task FailureCannotBecomeSuccessAndStillAttemptsCleanup(string failure)
    {
        var commands = new FakeCommands { Failure = failure };
        Assert.NotEqual(0, await new BackendTestRun(commands, TextWriter.Null).RunAsync(root.FullName, default));
        Assert.True(commands.CleanupAttempted);
        Assert.False(Directory.Exists(commands.ResultsDirectory));
        if (failure == "migration") Assert.DoesNotContain(commands.Calls, command => command.File == "dotnet" && command.Arguments[0] == "test");
    }

    [Fact]
    public async Task DockerUnavailableFailsBeforeCreatingDatabase()
    {
        var commands = new FakeCommands { Failure = "docker" };
        Assert.Equal(1, await new BackendTestRun(commands, TextWriter.Null).RunAsync(root.FullName, default));
        Assert.DoesNotContain(commands.Calls, command => command.Arguments[0] == "run");
    }

    [Fact]
    public async Task CancelledTestsUseAFreshTokenForCleanup()
    {
        using var cancellation = new CancellationTokenSource();
        var commands = new FakeCommands { CancelDuringTests = cancellation };
        Assert.Equal(130, await new BackendTestRun(commands, TextWriter.Null).RunAsync(root.FullName, cancellation.Token));
        Assert.True(commands.Removed);
        Assert.False(Directory.Exists(commands.ResultsDirectory));
    }

    [Fact]
    public async Task CleanupFailureDoesNotReplaceOriginalTestFailure()
    {
        var commands = new FakeCommands { Failure = "tests", FailCleanup = true };
        Assert.Equal(7, await new BackendTestRun(commands, TextWriter.Null).RunAsync(root.FullName, default));
        Assert.True(commands.CleanupAttempted);
    }

    public void Dispose() => root.Delete(recursive: true);

    private sealed class FakeCommands : ICommandRunner
    {
        public List<Command> Calls { get; } = [];
        public string? Failure { get; init; }
        public bool FailCleanup { get; init; }
        public CancellationTokenSource? CancelDuringTests { get; init; }
        public bool Removed { get; private set; }
        public bool CleanupAttempted { get; private set; }
        public string? ResultsDirectory { get; private set; }
        public string? Password { get; private set; }
        public void Protect(string value) { if (Password is null) Password = value; }

        public Task<CommandResult> RunAsync(Command command, string directory, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            Calls.Add(command);
            string operation = command.Arguments[0];
            if (command.File == "docker")
            {
                if (operation == "info" && Failure == "docker") return Result(1);
                if (operation == "run" && Failure == "creation") return Result(1);
                if (operation == "port") return Result(0, "127.0.0.1:54321\n");
                if (operation == "ps") return Result(0, "owned-container\n");
                if (operation == "rm")
                {
                    CleanupAttempted = true;
                    if (Failure == "cleanup" || FailCleanup) return Result(1);
                    Assert.Equal("owned-container", command.Arguments[^1]);
                    Removed = true;
                }
                return Result(0);
            }
            if (operation == "run") return Result(Failure == "migration" ? 1 : 0);
            ResultsDirectory = command.Arguments[^1];
            if (CancelDuringTests is not null)
            {
                CancelDuringTests.Cancel();
                cancellation.ThrowIfCancellationRequested();
            }
            ReportFixture.Write(Path.Combine(ResultsDirectory, "backend.trx"), Failure == "skipped" ? "NotExecuted" : Failure == "tests" ? "Failed" : "Passed");
            return Result(Failure == "tests" ? 7 : 0);
        }

        private static Task<CommandResult> Result(int code, string output = "") => Task.FromResult(new CommandResult(code, output));
    }
}
