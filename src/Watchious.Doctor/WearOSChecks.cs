namespace Watchious.Doctor;

public sealed class WearOSChecks(ICommandRunner runner, DotNet dotnet, DoctorSettings settings, string framework)
{
    private const string Area = "Wear OS";
    private static readonly TimeSpan _adbTimeout = TimeSpan.FromSeconds(20);
    private static readonly string _adbFile = OperatingSystem.IsWindows() ? "adb.exe" : "adb";

    public async IAsyncEnumerable<CheckResult> CheckAsync()
    {
        var workloadResult = await dotnet.RunAsync("msbuild", settings.Project, "-nologo", $"-p:TargetFramework={framework}", "-getProperty:TargetPlatformVersion", "-getItem:MissingWorkloadPack");
        var workload = MSBuildAnswer.Parse(workloadResult.Output);
        if (workload is null)
        {
            yield return CheckResult.Failed(Area, $"MSBuild can't read the project for {framework}: {workloadResult.Problem}");
            yield break;
        }

        if (workload.Items("MissingWorkloadPack").Count > 0)
        {
            yield return CheckResult.Failed(Area, "the android workload is missing. Install it: dotnet workload install android");
            yield break;
        }

        var workloadSetResult = await dotnet.RunAsync("workload", "--version");
        yield return CheckResult.Passed(Area, $"android workload (version {workloadSetResult.Output.Trim()})");

        var toolsResult = await FindToolsAsync(settings.AndroidSdkDirectory);
        var tools = MSBuildAnswer.Parse(toolsResult.Output);
        if (tools is null || !toolsResult.IsSuccess)
        {
            yield return CheckResult.Failed(Area, $".NET for Android can't look for the JDK and the Android SDK: {toolsResult.Problem}");
            yield break;
        }

        var androidSdk = tools.Property("_AndroidSdkDirectory");
        yield return CheckJdk(androidSdk is null ? await FindToolsWithoutAndroidSdkAsync() : tools);

        if (androidSdk is null || !Directory.Exists(androidSdk))
        {
            yield return CheckResult.Failed(Area, $"there is no Android SDK. Install Android Studio (https://developer.android.com/studio), or: {InstallCommand(DefaultAndroidSdk())}");
            yield break;
        }

        yield return CheckAndroidSdk(androidSdk, tools.Items("AndroidDependency"));

        await foreach (var result in CheckDevicesAsync(androidSdk))
        {
            yield return result;
        }
    }

    /// <summary>Asks .NET for Android itself where it finds the two, as a build does.</summary>
    private Task<CommandResult> FindToolsAsync(string? androidSdk)
    {
        // _AndroidAllowMissingSdkTooling: a tool that isn't there is no error, only an empty property.
        // _ResolveSdksDependsOnTargets: its target would need a restored project, only for the reference assemblies.
        return dotnet.RunAsync(
            "msbuild",
            settings.Project,
            "-nologo",
            "-t:_ResolveSdks;GetAndroidDependencies",
            $"-p:TargetFramework={framework}",
            "-p:_AndroidAllowMissingSdkTooling=true",
            "-p:_ResolveSdksDependsOnTargets=",
            $"-p:AndroidSdkDirectory={androidSdk}",
            $"-p:JavaSdkDirectory={settings.JavaSdkDirectory}",
            "-getProperty:_AndroidSdkDirectory,_JavaSdkDirectory,MinimumSupportedJavaVersion,LatestSupportedJavaVersion",
            "-getItem:AndroidDependency");
    }

    /// <summary>
    /// Where it finds the JDK when there is no Android SDK: it stops looking at the first of the two that is missing. A
    /// folder with an adb in it passes for an Android SDK.
    /// </summary>
    private async Task<MSBuildAnswer?> FindToolsWithoutAndroidSdkAsync()
    {
        var standIn = Directory.CreateTempSubdirectory("watchious-doctor-");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(standIn.CreateSubdirectory("platform-tools").FullName, _adbFile), string.Empty);
            var result = await FindToolsAsync(standIn.FullName);
            return MSBuildAnswer.Parse(result.Output);
        }
        finally
        {
            standIn.Delete(recursive: true);
        }
    }

    private static CheckResult CheckJdk(MSBuildAnswer? tools)
    {
        const string Install = "Install JDK 21: https://learn.microsoft.com/java/openjdk/download#openjdk-21 (or point JAVA_HOME at one)";
        var jdk = tools?.Property("_JavaSdkDirectory");
        if (tools is null || jdk is null || !Directory.Exists(jdk))
        {
            return CheckResult.Failed(Area, $"there is no JDK that .NET for Android finds. {Install}");
        }

        // It takes one that is too old when there is no other, and the build then fails with XA0031.
        var version = VersionOfJdk(jdk);
        var oldest = tools.Property("MinimumSupportedJavaVersion");
        if (version is not null && oldest is not null && DotNet.MajorOf(version) < DotNet.MajorOf(oldest))
        {
            return CheckResult.Failed(Area, $"the JDK in {jdk} is {version}, and .NET for Android needs {DotNet.MajorOf(oldest)} or newer. {Install}");
        }

        return CheckResult.Passed(Area, $"JDK {version} ({jdk})");
    }

    private static string? VersionOfJdk(string jdk)
    {
        var release = Path.Combine(jdk, "release");
        var line = File.Exists(release) ? File.ReadLines(release).FirstOrDefault(line => line.StartsWith("JAVA_VERSION=", StringComparison.Ordinal)) : null;
        return line?["JAVA_VERSION=".Length..].Trim('"');
    }

    private CheckResult CheckAndroidSdk(string androidSdk, IReadOnlyList<string> dependencies)
    {
        // A build takes the newest build tools that are there, and only the SDK manager needs the command-line tools.
        var missing = dependencies.Where(dependency => dependency.StartsWith("platforms/", StringComparison.Ordinal) || dependency == "platform-tools")
            .Where(dependency => !Directory.Exists(Path.Combine(androidSdk, dependency)))
            .ToList();
        var buildTools = Path.Combine(androidSdk, "build-tools");
        var hasBuildTools = Directory.Exists(buildTools) && Directory.EnumerateDirectories(buildTools).Any();
        if (!hasBuildTools)
        {
            missing.AddRange(dependencies.Where(dependency => dependency.StartsWith("build-tools/", StringComparison.Ordinal)));
        }

        if (missing.Count > 0)
        {
            return CheckResult.Failed(Area, $"the Android SDK in {androidSdk} has no {string.Join(", ", missing)}. Install what is missing: {InstallCommand(androidSdk)}");
        }

        var platforms = dependencies.Where(dependency => dependency.StartsWith("platforms/", StringComparison.Ordinal)).Select(Path.GetFileName);
        return CheckResult.Passed(Area, $"Android SDK with {string.Join(", ", platforms)} ({androidSdk})");
    }

    private string InstallCommand(string androidSdk)
    {
        return $"dotnet build -t:InstallAndroidDependencies -f {framework} \"-p:AndroidSdkDirectory={androidSdk}\" -p:AcceptAndroidSDKLicenses=true";
    }

    /// <summary>Where Android Studio puts it, so that .NET for Android finds it without being told.</summary>
    private static string DefaultAndroidSdk()
    {
        if (OperatingSystem.IsWindows())
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk");
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return OperatingSystem.IsMacOS() ? Path.Combine(home, "Library", "Android", "sdk") : Path.Combine(home, "Android", "Sdk");
    }

    private async IAsyncEnumerable<CheckResult> CheckDevicesAsync(string androidSdk)
    {
        var adb = Path.Combine(androidSdk, "platform-tools", _adbFile);
        if (!File.Exists(adb))
        {
            yield break;
        }

        // Any adb command starts the server when none runs yet. This one is started in a way that lets it keep running.
        await runner.RunAsync(new Command(adb, ["start-server"], LeavesServerRunning: true), _adbTimeout);
        var devicesResult = await runner.RunAsync(new Command(adb, ["devices"]), _adbTimeout);
        if (!devicesResult.IsSuccess)
        {
            yield return CheckResult.Failed(Area, $"adb doesn't answer: {devicesResult.Problem}. Start it again: adb kill-server");
            yield break;
        }

        var devices = devicesResult.Output.Split('\n', StringSplitOptions.TrimEntries)
            .Select(line => line.Split('\t'))
            .Where(parts => parts.Length == 2)
            .Select(parts => (Serial: parts[0], State: parts[1]))
            .ToArray();
        foreach (var (serial, state) in devices.Where(device => device.State != "device"))
        {
            var fix = state == "unauthorized" ? "Allow this computer in the dialog on the watch." : "Connect it again.";
            yield return CheckResult.Note(Area, $"adb can't use {serial}, which is {state}. {fix}");
        }

        var usable = devices.Where(device => device.State == "device").Select(device => device.Serial).ToArray();
        yield return usable.Length > 0
            ? CheckResult.Passed(Area, $"adb sees {string.Join(", ", usable)}")
            : CheckResult.Note(Area, "adb sees no watch and no emulator to run the app on. Start a Wear OS emulator from Android Studio's Device Manager, or connect a watch with adb debugging on.");
    }
}
