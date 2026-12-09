using System.Runtime.InteropServices;
using Eora.BackendTestRunner;

if (args is not ["--repo-root", var root])
{
    Console.Error.WriteLine("Use make test-backend a partir da raiz do repositório.");
    return 1;
}

using var cancellation = new CancellationTokenSource();
ConsoleCancelEventHandler cancel = (_, action) =>
{
    action.Cancel = true;
    cancellation.Cancel();
};
Console.CancelKeyPress += cancel;
using var terminate = OperatingSystem.IsWindows() ? null : PosixSignalRegistration.Create(PosixSignal.SIGTERM, action =>
{
    action.Cancel = true;
    cancellation.Cancel();
});
try
{
    return await new BackendTestRun(new CommandRunner(Console.Out), Console.Out,
        Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY")).RunAsync(root, cancellation.Token);
}
finally
{
    Console.CancelKeyPress -= cancel;
}
