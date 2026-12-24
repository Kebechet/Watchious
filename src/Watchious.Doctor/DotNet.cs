namespace Watchious.Doctor;

/// <summary>The dotnet of this computer.</summary>
public sealed class DotNet(ICommandRunner runner, DoctorSettings settings)
{
    private static readonly TimeSpan _timeout = TimeSpan.FromMinutes(2);

    public Task<CommandResult> RunAsync(params string[] arguments)
    {
        return runner.RunAsync(new Command(settings.DotNet, arguments, WorkingDirectory: Path.GetDirectoryName(settings.Project)), _timeout);
    }

    /// <summary>The major version of a target framework or an SDK: 10 of net10.0-android and of 10.0.404.</summary>
    public static int MajorOf(string version)
    {
        var digits = version.SkipWhile(character => !char.IsAsciiDigit(character)).TakeWhile(char.IsAsciiDigit).ToArray();
        return int.TryParse(digits, out var major) ? major : 0;
    }
}
