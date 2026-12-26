using System.Text.Json;

namespace Watchious.Testing;

/// <summary>An app in the watchOS simulator or on an Apple Watch. The test has to run on the Mac.</summary>
/// <param name="bundleIdentifier">The app's bundle identifier: the ApplicationId with .watchkitapp behind it.</param>
public sealed class WatchOSApp(string bundleIdentifier) : RemoteApp
{
    private bool _isStarted;
    private int _processId;

    /// <summary>
    /// The name or the UDID of the simulator, which is started if need be. By default the one that runs already.
    /// </summary>
    public string? Simulator { get; init; }

    /// <summary>The name or the UDID of an Apple Watch, instead of a simulator. It has to be on the Mac's network.</summary>
    public string? Device { get; init; }

    /// <summary>The language to start the app in, whatever the watch's own is: "sk-SK".</summary>
    public string? Language { get; init; }

    /// <inheritdoc />
    protected internal override bool IsOnNetwork => Device is not null;

    /// <inheritdoc />
    public override string ToString()
    {
        return $"The app {bundleIdentifier}";
    }

    /// <inheritdoc />
    protected internal override async Task StartAsync(Uri inspectorUrl, CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsMacOS())
        {
            throw new PlatformNotSupportedException("Apple Watch apps, also those in the simulator, can only be tested on a Mac.");
        }

        string[] arguments = [$"--watchious-inspector={inspectorUrl}"];
        if (Language is not null)
        {
            arguments = [.. arguments, "-AppleLanguages", $"({Language})", "-AppleLocale", Language.Replace('-', '_')];
        }

        if (Device is not null)
        {
            await StartOnDeviceAsync(arguments, cancellationToken);
            return;
        }

        if (Simulator is not null)
        {
            await SimctlAsync(["bootstatus", Simulator, "-b"], cancellationToken);
        }

        try
        {
            await SimctlAsync(["get_app_container", Simulator ?? "booted", bundleIdentifier], cancellationToken);
        }
        catch (InvalidOperationException exception) when (exception.Message.Contains("No such file", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{this} isn't in the simulator. dotnet build -t:Run -f net10.0-watchos puts it there.", exception);
        }

        await TerminateAsync();
        await SimctlAsync(["launch", Simulator ?? "booted", bundleIdentifier, .. arguments], cancellationToken);
        _isStarted = true;
    }

    /// <inheritdoc />
    protected internal override async Task StopAsync()
    {
        if (!_isStarted)
        {
            return;
        }

        _isStarted = false;
        if (Device is not null)
        {
            await Tool.RunAsync("xcrun", ["devicectl", "device", "process", "terminate", "--device", Device, "--pid", $"{_processId}"], CancellationToken.None);
            return;
        }

        await TerminateAsync();
    }

    /// <inheritdoc />
    protected internal override async Task<byte[]> TakeScreenshotAsync(CancellationToken cancellationToken)
    {
        // Both take a file only.
        var file = Path.Combine(Path.GetTempPath(), $"watchious-{Guid.NewGuid():N}.png");
        try
        {
            if (Device is not null)
            {
                await Tool.RunAsync("xcrun", ["devicectl", "device", "capture", "screenshot", "--device", Device, "--destination", file], cancellationToken);
            }
            else
            {
                await SimctlAsync(["io", Simulator ?? "booted", "screenshot", "--type=png", "--mask=ignored", file], cancellationToken);
            }

            return await File.ReadAllBytesAsync(file, cancellationToken);
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static Task<string> SimctlAsync(string[] arguments, CancellationToken cancellationToken)
    {
        return Tool.RunAsync("xcrun", ["simctl", .. arguments], cancellationToken);
    }

    private async Task StartOnDeviceAsync(string[] arguments, CancellationToken cancellationToken)
    {
        var resultFile = Path.GetTempFileName();
        try
        {
            await Tool.RunAsync(
                "xcrun",
                ["devicectl", "device", "process", "launch", "--terminate-existing", "--device", Device!, "--json-output", resultFile, bundleIdentifier, "--", .. arguments],
                cancellationToken);
            using var result = JsonDocument.Parse(await File.ReadAllBytesAsync(resultFile, cancellationToken));
            _processId = result.RootElement.GetProperty("result").GetProperty("process").GetProperty("processIdentifier").GetInt32();
            _isStarted = true;
        }
        finally
        {
            File.Delete(resultFile);
        }
    }

    // An app that doesn't run is no failure.
    private async Task TerminateAsync()
    {
        try
        {
            await SimctlAsync(["terminate", Simulator ?? "booted", bundleIdentifier], CancellationToken.None);
        }
        catch (InvalidOperationException)
        {
        }
    }
}
