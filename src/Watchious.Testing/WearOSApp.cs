namespace Watchious.Testing;

/// <summary>An app on a Wear OS watch or emulator.</summary>
/// <param name="packageName">The app's ApplicationId.</param>
public sealed class WearOSApp(string packageName) : RemoteApp
{
    private readonly List<int> _reversedPorts = [];
    private string? _adb;
    private string? _earlierLanguages;

    /// <summary>
    /// The watch, as "adb devices" names it: "emulator-5554". By default the one in the environment variable ANDROID_SERIAL, or
    /// else the only one there.
    /// </summary>
    public string? Serial { get; init; }

    /// <summary>Whether to take away what the app has stored, and its permissions, before it starts.</summary>
    public bool ClearsData { get; init; }

    /// <summary>
    /// The language to start the app in, as if the user had picked it for the app in the watch's settings: "sk-SK".
    /// </summary>
    /// <remarks>
    /// When the test ends, the app gets back the one it had. It needs Wear OS 4 or later. By default the app has the watch's
    /// language.
    /// </remarks>
    public string? Language { get; init; }

    /// <summary>
    /// Ports of this computer that the app reaches at "localhost", such as that of a server which the test starts.
    /// </summary>
    /// <remarks>
    /// In the watchOS simulator all of them are there anyway. ⚠️ Android refuses plain http unless the app allows it.
    /// </remarks>
    public IReadOnlyList<int> ComputerPorts { get; init; } = [];

    /// <summary>
    /// Where the Android SDK is. By default the one in the environment variable ANDROID_HOME, or where Android Studio and
    /// Visual Studio install it.
    /// </summary>
    public string? AndroidSdkDirectory { get; init; }

    /// <inheritdoc />
    public override string ToString()
    {
        return $"The app {packageName}";
    }

    /// <inheritdoc />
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
        await UseLanguageAsync(cancellationToken);
        foreach (var port in ComputerPorts.Append(inspectorUrl.Port))
        {
            await RunAsync(["reverse", $"tcp:{port}", $"tcp:{port}"], cancellationToken);
            _reversedPorts.Add(port);
        }

        await ShellAsync("input keyevent KEYCODE_WAKEUP", cancellationToken);
        var start = await ShellAsync($"am start -n {activity} -a android.intent.action.MAIN -c android.intent.category.LAUNCHER --es watchious_inspector {inspectorUrl}", cancellationToken);
        if (start.Contains("Error", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"The watch couldn't start {packageName}: {start.Trim()}");
        }
    }

    /// <inheritdoc />
    protected internal override async Task StopAsync()
    {
        if (_reversedPorts.Count > 0)
        {
            await ShellAsync($"am force-stop {packageName}", CancellationToken.None);
            foreach (var port in _reversedPorts)
            {
                await RunAsync(["reverse", "--remove", $"tcp:{port}"], CancellationToken.None);
            }

            _reversedPorts.Clear();
        }

        if (_earlierLanguages is not null)
        {
            await SetLanguagesAsync(_earlierLanguages, CancellationToken.None);
            _earlierLanguages = null;
        }
    }

    /// <inheritdoc />
    protected internal override Task<byte[]> TakeScreenshotAsync(CancellationToken cancellationToken)
    {
        // exec-out, as adb's shell can change the bytes on their way.
        return Tool.RunForBytesAsync(_adb!, Arguments(["exec-out", "screencap", "-p"]), cancellationToken);
    }

    private async Task UseLanguageAsync(CancellationToken cancellationToken)
    {
        if (Language is null)
        {
            return;
        }

        string languages;
        try
        {
            languages = await ShellAsync($"cmd locale get-app-locales {packageName} --user current", cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException($"The watch can't start {packageName} in the language {Language}, which needs Wear OS 4 or later: {exception.Message}", exception);
        }

        // "Locales for com.companyname.myapp for user 0 are [sk-SK]"
        _earlierLanguages = languages[(languages.LastIndexOf('[') + 1)..].TrimEnd().TrimEnd(']');
        await SetLanguagesAsync(Language, cancellationToken);
    }

    private Task SetLanguagesAsync(string languages, CancellationToken cancellationToken)
    {
        return ShellAsync($"cmd locale set-app-locales {packageName} --user current --locales '{languages}'", cancellationToken);
    }

    private Task<string> ShellAsync(string command, CancellationToken cancellationToken)
    {
        return RunAsync(["shell", command], cancellationToken);
    }

    private Task<string> RunAsync(string[] arguments, CancellationToken cancellationToken)
    {
        return Tool.RunAsync(_adb!, Arguments(arguments), cancellationToken);
    }

    private string[] Arguments(string[] arguments)
    {
        return Serial is null ? arguments : ["-s", Serial, .. arguments];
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
