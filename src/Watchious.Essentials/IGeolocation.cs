namespace Watchious.Essentials;

// MAUI Essentials' IGeolocation, for the watch's own position: one reading, or updates while the app is in the
// foreground. Each call asks for the location permission first if the user hasn't answered yet, and throws
// PermissionException when it's denied, or FeatureNotEnabledException while the watch's location is turned off. The app declares it in its project:
// <WatchiousUsageDescription Include="Location" Text="Why the app needs it." />.
// LocationChanged and ListeningFailed are raised on the platform's thread; a page updates itself through InvokeAsync.
public interface IGeolocation
{
    bool IsSupported { get; }

    // Whether the watch has a GPS of its own. Without one it knows its position only near its phone, or near a Wi-Fi that Google knows.
    bool HasGps { get; }

    bool IsListeningForeground { get; }

    Task<Location?> GetLastKnownLocationAsync();

    // Null when no position could be found in time.
    Task<Location?> GetLocationAsync(GeolocationRequest? request = null, CancellationToken cancellationToken = default);

    Task<bool> StartListeningForegroundAsync(GeolocationListeningRequest request);

    void StopListeningForeground();

    event EventHandler<GeolocationLocationChangedEventArgs>? LocationChanged;

    // PositionUnavailable: no position can be found now, on Wear OS none has come for a minute. The listening goes on, and
    // LocationChanged comes again once there is one.
    event EventHandler<GeolocationListeningFailedEventArgs>? ListeningFailed;
}

// Accuracies in metres, altitude above sea level, speed in metres per second, course in degrees from true north.
public sealed record Location(double Latitude, double Longitude, DateTimeOffset Timestamp)
{
    public double? Altitude { get; init; }

    public double? Accuracy { get; init; }

    public double? VerticalAccuracy { get; init; }

    public double? Speed { get; init; }

    public double? Course { get; init; }
}

// Default is Medium. A watch away from its phone may find no position below High: Wear OS turns its GPS on only for High
// and Best, so a workout asks for one of those.
public enum GeolocationAccuracy
{
    Default,
    Lowest,
    Low,
    Medium,
    High,
    Best,
}

public sealed class GeolocationRequest
{
    public GeolocationAccuracy DesiredAccuracy { get; init; } = GeolocationAccuracy.Default;

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);
}

public sealed class GeolocationListeningRequest
{
    public GeolocationAccuracy DesiredAccuracy { get; init; } = GeolocationAccuracy.Default;

    public TimeSpan MinimumTime { get; init; } = TimeSpan.FromSeconds(1);

    // How much later than measured a position may come, several of them together then, which lets the watch sleep in between. Wear OS
    // groups only from twice MinimumTime on, and hands over what it has when the screen comes back on. Not on an Apple Watch and
    // on Wear OS 3, where each position comes at once.
    public TimeSpan MaximumDelay { get; init; }
}

public sealed class GeolocationLocationChangedEventArgs(Location location) : EventArgs
{
    public Location Location { get; } = location;
}

public enum GeolocationError
{
    PositionUnavailable,
    Unauthorized,
}

public sealed class GeolocationListeningFailedEventArgs(GeolocationError error) : EventArgs
{
    public GeolocationError Error { get; } = error;
}
