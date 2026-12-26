namespace Watchious.Testing;

// An app on a Wear OS watch or emulator, by its ApplicationId.
public sealed class WearOSApp(string packageName) : RemoteApp
{
    private string? _adb;
    private int _port;

    // As "adb devices" names the watch: "emulator-5554". By default the one in the environment variable ANDROID_SERIAL, or else the only
    // one there.
    public string? Serial { get; init; }

    // Takes away what the app has stored, and its permissions, before it starts.
    public bool ClearsData { get; init; }

    // By default the Android SDK in the environment variable ANDROID_HOME, or where Android Studio and Visual Studio install it.
    public string? AndroidSdkDirectory { get; init; }

    public override string ToString()
    {
        return $"The app {packageName}";
    }

    protected internal override async Task StartAsync(Uri inspectorUrl, CancellationToken cancellationToken)
    {
        _adb = FindAdb();
        await Tool.StartServerAsync(_adb, cancellationToken);
        var package = await ShellAsync($"dumpsys package {packageName}", cancellationToken);
        if (!package.Contains($"Package [{packageName}]", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{this} isn't on the watch. dotnet build -t:Run -f net10.0-android puts it there.");
        }

        if (!package.Contains(" DEBUGGABLE ", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{this} on the watch isn't a Debug build, which is the only one that a test can use.");
        }

        var launcher = await ShellAsync($"cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER {packageName}", cancellationToken);
        var activity = launcher.Split('\n', StringSplitOptions.TrimEntries).LastOrDefault(line => line.StartsWith(packageName + "/", StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"{this} has no activity for the launcher.");
        await ShellAsync(ClearsData ? $"pm clear {packageName}" : $"am force-stop {packageName}", cancellationToken);
        await RunAsync(["reverse", $"tcp:{inspectorUrl.Port}", $"tcp:{inspectorUrl.Port}"], cancellationToken);
        _port = inspectorUrl.Port;
        await ShellAsync("input keyevent KEYCODE_WAKEUP", cancellationToken);
        var start = await ShellAsync($"am start -n {activity} -a android.intent.action.MAIN -c android.intent.category.LAUNCHER --es watchious_inspector {inspectorUrl}", cancellationToken);
        if (start.Contains("Error", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"The watch couldn't start {packageName}: {start.Trim()}");
        }
    }

    protected internal override async Task StopAsync()
    {
        if (_port == 0)
        {
            return;
        }

        await ShellAsync($"am force-stop {packageName}", CancellationToken.None);
        await RunAsync(["reverse", "--remove", $"tcp:{_port}"], CancellationToken.None);
        _port = 0;
    }

    private Task<string> ShellAsync(string command, CancellationToken cancellationToken)
    {
        return RunAsync(["shell", command], cancellationToken);
    }

    private Task<string> RunAsync(string[] arguments, CancellationToken cancellationToken)
    {
        return Tool.RunAsync(_adb!, Serial is null ? arguments : ["-s", Serial, .. arguments], cancellationToken);
    }

    private string FindAdb()
    {
        var name = OperatingSystem.IsWindows() ? "adb.exe" : "adb";
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string?[] sdks =
        [
            AndroidSdkDirectory,
            Environment.GetEnvironmentVariable("ANDROID_HOME"),
            Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Android", "android-sdk"),
            Path.Combine(home, "Library", "Android", "sdk"),
            Path.Combine(home, "Android", "Sdk"),
        ];
        return sdks.Where(sdk => !string.IsNullOrEmpty(sdk)).Select(sdk => Path.Combine(sdk!, "platform-tools", name)).FirstOrDefault(File.Exists)
            ?? throw new InvalidOperationException("There is no Android SDK with adb. Set the environment variable ANDROID_HOME or the AndroidSdkDirectory to its folder.");
    }
}
