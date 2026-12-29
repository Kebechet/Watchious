using System.Text.Json;
using Watchious.Testing;

namespace Watchious.Screenshots;

/// <summary>A watchOS simulator of this Mac.</summary>
public sealed record WatchSimulator(string Id, string Name, Version Version)
{
    private const string WatchRuntime = "com.apple.CoreSimulator.SimRuntime.watchOS-";

    /// <summary>Starts the simulator and puts the app into it.</summary>
    public static async Task<WatchSimulator> PrepareAsync(ScreenshotSettings settings)
    {
        var list = await SimctlAsync("list", "--json", "devices", "available");
        var simulator = Choose(list, settings.Watch, settings.MinimumWatchOSVersion);
        await Tool.StartSimulatorAsync(simulator.Id, CancellationToken.None);
        await SimctlAsync("install", simulator.Id, settings.AppBundle!);
        return simulator;
    }

    /// <param name="list">What simctl list --json devices prints.</param>
    /// <param name="watch">A name or a UDID. Without one, the largest watch whose pictures App Store Connect takes.</param>
    /// <param name="minimumVersion">Of watchOS, below which the app can't be installed.</param>
    public static WatchSimulator Choose(string list, string? watch, Version minimumVersion)
    {
        using var document = JsonDocument.Parse(list);
        var simulators = document.RootElement.GetProperty("devices").EnumerateObject()
            .Where(runtime => runtime.Name.StartsWith(WatchRuntime, StringComparison.Ordinal))
            .SelectMany(runtime => runtime.Value.EnumerateArray().Select(device => new WatchSimulator(
                device.GetProperty("udid").GetString()!,
                device.GetProperty("name").GetString()!,
                Version.Parse(runtime.Name[WatchRuntime.Length..].Replace('-', '.')))))
            .Where(simulator => simulator.Version >= minimumVersion)
            .OrderByDescending(simulator => simulator.Version)
            .ToList();
        if (watch is not null)
        {
            return simulators.FirstOrDefault(simulator => simulator.Id.Equals(watch, StringComparison.OrdinalIgnoreCase))
                // dotnet run gives a simulator that it makes the watchOS version as part of its name.
                ?? simulators.FirstOrDefault(simulator => simulator.Name == watch || simulator.Name == $"{watch} (watchOS {simulator.Version})")
                ?? throw new InvalidOperationException($"the Mac has no simulator \"{watch}\" with watchOS {minimumVersion} or later (xcrun simctl list devices available).");
        }

        return StoreRules.AppStoreWatchSizes
            .Select(size => simulators.FirstOrDefault(simulator => simulator.Name.Contains(size, StringComparison.Ordinal)))
            .FirstOrDefault(simulator => simulator is not null)
            ?? throw new InvalidOperationException($"the Mac has no 44, 46 or 49 mm watch simulator with watchOS {minimumVersion} or later, whose pictures App Store Connect takes. Xcode makes one under Window > Devices and Simulators.");
    }

    private static Task<string> SimctlAsync(params string[] arguments)
    {
        return Tool.RunAsync("xcrun", ["simctl", .. arguments], CancellationToken.None);
    }
}
