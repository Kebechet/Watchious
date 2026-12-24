namespace Watchious.Doctor;

public sealed class DotNetChecks(DotNet dotnet, DoctorSettings settings)
{
    private const string Area = ".NET";

    public async IAsyncEnumerable<CheckResult> CheckAsync()
    {
        var versionResult = await dotnet.RunAsync("--version");
        if (!versionResult.IsSuccess)
        {
            yield return CheckResult.Failed(Area, $"dotnet can't pick a .NET SDK: {versionResult.Problem}. Install it (https://dotnet.microsoft.com/download), or change the global.json that asks for it.");
            yield break;
        }

        var sdkVersion = versionResult.Output.Trim();
        var globalJson = GlobalJson.Find(Path.GetDirectoryName(settings.Project)!);
        var origin = globalJson is null ? string.Empty : $", which {globalJson.Path} asks for ({globalJson.SdkVersion})";
        var newestTarget = settings.TargetFrameworks.Select(DotNet.MajorOf).DefaultIfEmpty().Max();
        if (newestTarget > DotNet.MajorOf(sdkVersion))
        {
            var fix = globalJson is null ? "Install it: https://dotnet.microsoft.com/download" : "Install it (https://dotnet.microsoft.com/download) and ask for it in the global.json.";
            yield return CheckResult.Failed(Area, $"the app targets .NET {newestTarget}, and this is .NET SDK {sdkVersion}{origin}. .NET {newestTarget} needs its own SDK. {fix}");
            yield break;
        }

        yield return CheckResult.Passed(Area, $".NET SDK {sdkVersion}{origin}");
    }
}
