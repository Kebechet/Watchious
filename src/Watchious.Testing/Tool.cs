using System.Diagnostics;

namespace Watchious.Testing;

// Runs adb and xcrun.
internal static class Tool
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(3);

    // What the program prints. Throws an InvalidOperationException with its error when it fails.
    public static async Task<string> RunAsync(string fileName, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(fileName, arguments) { RedirectStandardOutput = true, RedirectStandardError = true };
        using var process = Process.Start(start)!;
        var command = $"{Path.GetFileNameWithoutExtension(fileName)} {string.Join(' ', arguments)}";
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        stopping.CancelAfter(Timeout);
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(stopping.Token);
            var error = process.StandardError.ReadToEndAsync(stopping.Token);
            await process.WaitForExitAsync(stopping.Token);
            var text = await output;
            var errorText = await error;
            return process.ExitCode == 0
                ? text
                : throw new InvalidOperationException($"{command} failed: {(errorText.Trim().Length > 0 ? errorText : text).Trim()}");
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException($"{command} didn't end within {Timeout.TotalMinutes:0} minutes.");
        }
    }

    // The first call of adb starts a server that goes on running. On Windows it would get the handles of the test's own output, and whoever
    // reads that, such as dotnet test in a pipe, would wait for the server's end. The shell gives none.
    public static async Task StartServerAsync(string adb, CancellationToken cancellationToken)
    {
        var start = OperatingSystem.IsWindows()
            ? new ProcessStartInfo(adb, "start-server") { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden }
            : new ProcessStartInfo(adb, "start-server") { RedirectStandardOutput = true, RedirectStandardError = true };
        using var process = Process.Start(start)!;
        await process.WaitForExitAsync(cancellationToken);
    }
}
