using System.Diagnostics;
using Xunit;

namespace Watchious.Core.Tests;

// Runs a target of a project that a test wrote, for the SDK's build files.
internal static class MSBuildRun
{
    public static async Task<(int ExitCode, string Output)> StartAsync(string project, string target, params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, WorkingDirectory = Path.GetDirectoryName(project)! };
        foreach (var argument in (string[])["msbuild", project, "-nologo", $"-t:{target}", "-nodeReuse:false", .. arguments])
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        return (process.ExitCode, output);
    }
}
