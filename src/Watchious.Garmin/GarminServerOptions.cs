using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Watchious.Garmin;

/// <summary>How the phone serves the app to a Garmin watch.</summary>
public sealed class GarminServerOptions
{
    /// <summary>The port, on the phone itself only. The watch's app has the same one in its Phone.mc.</summary>
    public int Port { get; init; } = GarminServer.DefaultPort;

    /// <summary>
    /// The file that keeps which watches the user has accepted, in the app's own folder: <c>Path.Combine(FileSystem.AppDataDirectory,
    /// "garmin-watches")</c>.
    /// </summary>
    public required string PairedWatchesPath { get; init; }

    /// <summary>
    /// Adds what the app's pages inject, such as the phone's IPreferences. Watchious has no watch APIs for a Garmin watch, so a page
    /// that injects another one of them fails.
    /// </summary>
    public Action<IServiceCollection>? ConfigureServices { get; init; }

    /// <summary>Hears why a watch got no answer, such as an exception while the app was created.</summary>
    public ILogger? Logger { get; init; }

    /// <summary>
    /// How long the phone waits for a change before it answers the watch that there is none. 10 seconds by default, as nobody has
    /// written down how long Garmin's phone app waits.
    /// </summary>
    public TimeSpan HoldTime { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>How long the watch's app may be silent before its pages are closed. A minute by default.</summary>
    public TimeSpan SessionTimeout { get; init; } = TimeSpan.FromMinutes(1);
}
