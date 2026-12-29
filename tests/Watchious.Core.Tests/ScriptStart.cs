using System.Diagnostics;
using Xunit;

namespace Watchious.Core.Tests;

// One of the build's scripts for the Mac, run with stand-ins for its tools.
internal static class ScriptStart
{
    private const string Git = @"C:\Program Files\Git";
    private const string GitBash = $@"{Git}\bin\bash.exe";

    public static void SkipWithoutBash()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() && !File.Exists(GitBash), "The script needs Git's bash on Windows.");
    }

    public static ProcessStartInfo Create(string script, string standIns)
    {
        var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? GitBash : "bash", [script])
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        var folders = new List<string?> { standIns, start.Environment["PATH"] };
        if (OperatingSystem.IsWindows())
        {
            // With shasum, which only a login shell of Git finds.
            folders.Add($@"{Git}\usr\bin\core_perl");
        }

        start.Environment["PATH"] = string.Join(Path.PathSeparator, folders);
        return start;
    }
}
