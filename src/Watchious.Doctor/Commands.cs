using System.ComponentModel;
using System.Diagnostics;

namespace Watchious.Doctor;

/// <param name="LeavesServerRunning">adb does. On Windows its output can't be read then.</param>
public sealed record Command(
    string FileName,
    IReadOnlyList<string> Arguments,
    string? Input = null,
    string? WorkingDirectory = null,
    bool LeavesServerRunning = false);

/// <param name="ExitCode">Null when the program isn't there or didn't answer in time.</param>
public sealed record CommandResult(int? ExitCode, string Output, string Error)
{
    public bool IsSuccess => ExitCode == 0;

    /// <summary>The first line that says something, for a message.</summary>
    public string Problem => $"{Error}\n{Output}".Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? $"exit code {ExitCode}";
}

public interface ICommandRunner
{
    Task<CommandResult> RunAsync(Command command, TimeSpan timeout);
}

public sealed class CommandRunner : ICommandRunner
{
    public async Task<CommandResult> RunAsync(Command command, TimeSpan timeout)
    {
        var start = CreateStart(command);
        using var process = new Process { StartInfo = start };
        try
        {
            process.Start();
        }
        catch (Win32Exception exception)
        {
            return new CommandResult(null, string.Empty, exception.Message);
        }

        var output = start.RedirectStandardOutput ? process.StandardOutput.ReadToEndAsync() : Task.FromResult(string.Empty);
        var error = start.RedirectStandardError ? process.StandardError.ReadToEndAsync() : Task.FromResult(string.Empty);
        if (start.RedirectStandardInput)
        {
            await WriteInputAsync(process, command.Input);
        }

        using var cancellation = new CancellationTokenSource(timeout);
        try
        {
            await process.WaitForExitAsync(cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            return new CommandResult(null, string.Empty, $"{Path.GetFileName(command.FileName)} didn't answer within {timeout.TotalSeconds:0} seconds");
        }

        // A program that the command left running can keep the pipes open.
        await Task.WhenAny(Task.WhenAll(output, error), Task.Delay(TimeSpan.FromSeconds(2)));
        return new CommandResult(process.ExitCode, output.IsCompletedSuccessfully ? output.Result : string.Empty, error.IsCompletedSuccessfully ? error.Result : string.Empty);
    }

    private static ProcessStartInfo CreateStart(Command command)
    {
        // Windows gives a child process every handle that can be inherited, and so it goes on to a server that the child
        // starts: the doctor's output, and the output of the build that runs the doctor. Whoever reads one of them, such as
        // `dotnet msbuild -t:WatchiousDoctor | findstr adb`, waits until the server ends. The shell gives no handles.
        if (command.LeavesServerRunning && OperatingSystem.IsWindows())
        {
            return new ProcessStartInfo(command.FileName, command.Arguments)
            {
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = command.WorkingDirectory ?? string.Empty,
            };
        }

        var start = new ProcessStartInfo(command.FileName, command.Arguments)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = command.WorkingDirectory ?? string.Empty,
        };
        // The dotnet that runs the doctor's target points the ones it starts at its own SDK with these.
        foreach (var name in start.Environment.Keys.Where(name => name.StartsWith("MSBuild", StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            start.Environment.Remove(name);
        }

        start.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        start.Environment["DOTNET_NOLOGO"] = "1";
        return start;
    }

    private static async Task WriteInputAsync(Process process, string? input)
    {
        try
        {
            if (input is not null)
            {
                await process.StandardInput.WriteAsync(input);
            }

            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // It ended without reading its input, and says why in its error output.
        }
    }
}
