using System.ComponentModel;
using System.Diagnostics;

namespace Watchious.Doctor;

public sealed record Command(string FileName, IReadOnlyList<string> Arguments, string? Input = null, string? WorkingDirectory = null);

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

        using var process = new Process { StartInfo = start };
        try
        {
            process.Start();
        }
        catch (Win32Exception exception)
        {
            return new CommandResult(null, string.Empty, exception.Message);
        }

        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await WriteInputAsync(process, command.Input);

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

        // A server that the command left running (adb's) can keep the pipes open.
        await Task.WhenAny(Task.WhenAll(output, error), Task.Delay(TimeSpan.FromSeconds(2)));
        return new CommandResult(process.ExitCode, output.IsCompletedSuccessfully ? output.Result : string.Empty, error.IsCompletedSuccessfully ? error.Result : string.Empty);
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
