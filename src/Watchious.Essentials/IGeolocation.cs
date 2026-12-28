using System.Text.Json.Serialization;

namespace Watchious.Essentials;

/// <summary>
/// MAUI Essentials' IGeolocation, for the watch's own position: one reading, or updates while the app is in the foreground, and with
/// GeolocationListeningRequest.Background also while the wrist is down.
/// </summary>
/// <remarks>
/// Each call asks for the location permission first if the user hasn't answered yet, and throws PermissionException when it's
/// denied, or FeatureNotEnabledException while the watch's location is turned off. The app declares it in its project:
/// <code>
/// &lt;WatchiousUsageDescription Include="Location" Text="Why the app needs it." /&gt;
/// </code>
/// LocationChanged and ListeningFailed are raised on the platform's thread; a page updates itself through InvokeAsync.
/// </remarks>
public interface IGeolocation
{
    /// <summary>Whether the watch can find its position at all.</summary>
    bool IsSupported { get; }

    /// <summary>
    /// Whether the watch has a GPS of its own. Without one it knows its position only near its phone, or near a Wi-Fi that
    /// Google knows.
    /// </summary>
    bool HasGps { get; }

    /// <summary>Whether StartListeningForegroundAsync is under way.</summary>
    bool IsListeningForeground { get; }

    /// <summary>The position that the watch found last, at once, which may be an old one.</summary>
    /// <returns>The position with its time, or null when the watch knows none.</returns>
    Task<Location?> GetLastKnownLocationAsync();

    /// <summary>Finds the watch's position now.</summary>
    /// <param name="request">How exact, and how long to wait.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    /// <returns>The position, or null when none could be found in time.</returns>
    Task<Location?> GetLocationAsync(GeolocationRequest? request = null, CancellationToken cancellationToken = default);

    /// <summary>Reports the position again and again through LocationChanged, until StopListeningForeground.</summary>
    /// <param name="request">How exact, and how often.</param>
    /// <returns>False when the watch has nothing to find its position with now.</returns>
    /// <exception cref="InvalidOperationException">It is already listening, or Android didn't let it go on in the background.</exception>
    /// <exception cref="FeatureNotSupportedException">The app's project doesn't allow the request's Background.</exception>
    Task<bool> StartListeningForegroundAsync(GeolocationListeningRequest request);

    /// <summary>Ends StartListeningForegroundAsync. Does nothing when it isn't listening.</summary>
    void StopListeningForeground();

    /// <summary>A new position came.</summary>
    event EventHandler<GeolocationLocationChangedEventArgs>? LocationChanged;

    /// <summary>No position comes at the moment.</summary>
    /// <remarks>
    /// PositionUnavailable: no position can be found now, on Wear OS none has come for a minute. The listening goes on, and
    /// LocationChanged comes again once there is one.
    /// </remarks>
    event EventHandler<GeolocationListeningFailedEventArgs>? ListeningFailed;
}

/// <summary>Where the watch was at a time.</summary>
/// <remarks>
/// Accuracies in metres, altitude above sea level, speed in metres per second, course in degrees from true north.
/// </remarks>
/// <param name="Latitude">The latitude in degrees, north of the equator above 0.</param>
/// <param name="Longitude">The longitude in degrees, east of Greenwich above 0.</param>
/// <param name="Timestamp">When the watch was there.</param>
[method: JsonConstructor]
public sealed record Location(double Latitude, double Longitude, DateTimeOffset Timestamp)
{
    /// <summary>A place, such as a pin's on a map. As in MAUI, its Timestamp is the time now.</summary>
    /// <param name="latitude">The latitude in degrees, north of the equator above 0.</param>
    /// <param name="longitude">The longitude in degrees, east of Greenwich above 0.</param>
    public Location(double latitude, double longitude)
        : this(latitude, longitude, DateTimeOffset.UtcNow)
    {
    }

    /// <summary>The height above sea level in metres, or null when it isn't known.</summary>
    public double? Altitude { get; init; }

    /// <summary>How far the true position may be away, in metres, or null when it isn't known.</summary>
    public double? Accuracy { get; init; }

    /// <summary>How far the true Altitude may be away, in metres, or null when it isn't known.</summary>
    public double? VerticalAccuracy { get; init; }

    /// <summary>The speed in metres per second, or null when it isn't known.</summary>
    public double? Speed { get; init; }

    /// <summary>The direction of the movement in degrees from true north, clockwise, or null when it isn't known.</summary>
    public double? Course { get; init; }
}

/// <summary>How exact a position has to be. More exact takes longer and more of the battery.</summary>
/// <remarks>
/// Default is Medium. A watch away from its phone may find no position below High: Wear OS turns its GPS on only for High and
/// Best, so a workout asks for one of those.
/// </remarks>
public enum GeolocationAccuracy
{
    /// <summary>The same as Medium.</summary>
    Default,

    /// <summary>The least of the battery: about 3 km on an Apple Watch.</summary>
    Lowest,

    /// <summary>About 1 km on an Apple Watch. The same as Lowest on Wear OS.</summary>
    Low,

    /// <summary>About 100 m on an Apple Watch.</summary>
    Medium,

    /// <summary>With the GPS: about 10 m on an Apple Watch.</summary>
    High,

    /// <summary>As exact as the watch can. The same as High on Wear OS.</summary>
    Best,
}

/// <summary>What GetLocationAsync looks for.</summary>
public sealed class GeolocationRequest
{
    /// <summary>How exact the position has to be. Default without one.</summary>
    public GeolocationAccuracy DesiredAccuracy { get; init; } = GeolocationAccuracy.Default;

    /// <summary>How long to wait for the position. 30 seconds by default.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);
}

/// <summary>What StartListeningForegroundAsync reports.</summary>
public sealed class GeolocationListeningRequest
{
    /// <summary>How exact the positions have to be. Default without one.</summary>
    public GeolocationAccuracy DesiredAccuracy { get; init; } = GeolocationAccuracy.Default;

    /// <summary>The time between two positions, at least. A second by default.</summary>
    public TimeSpan MinimumTime { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// How much later than measured a position may come, several of them together then, which lets the watch sleep in between.
    /// </summary>
    /// <remarks>
    /// Wear OS groups only from twice MinimumTime on, and hands over what it has when the screen comes back on. Not on an Apple
    /// Watch and on Wear OS 3, where each position comes at once.
    /// </remarks>
    public TimeSpan MaximumDelay { get; init; }

    /// <summary>
    /// Goes on with the wrist down and behind other apps too, until StopListeningForeground. Null: only while the app is on the
    /// screen.
    /// </summary>
    /// <remarks>
    /// The app's project allows it:
    /// <code>
    /// &lt;WatchiousBackgroundLocation&gt;true&lt;/WatchiousBackgroundLocation&gt;
    /// </code>
    /// The listening starts while the app is on the screen, and the permission for the location while the app is used is enough. The
    /// app runs all the time, which takes more of the battery: stop it when the user is done.
    /// </remarks>
    public BackgroundListening? Background { get; init; }
}

/// <summary>Listening to the position that goes on in the background. Wear OS shows it as an ongoing activity on the watch face.</summary>
public sealed class BackgroundListening
{
    /// <summary>What the user does, such as "On the way home", which Wear OS shows under the app's name.</summary>
    public string? Text { get; init; }

    /// <summary>The page that opens when the user taps the ongoing activity on Wear OS.</summary>
    public string? Route { get; init; }
}

/// <summary>What IGeolocation.LocationChanged tells.</summary>
/// <param name="location">The new position.</param>
public sealed class GeolocationLocationChangedEventArgs(Location location) : EventArgs
{
    /// <summary>The new position.</summary>
    public Location Location { get; } = location;
}

/// <summary>Why no position comes.</summary>
public enum GeolocationError
{
    /// <summary>The watch can't find its position now.</summary>
    PositionUnavailable,

    /// <summary>The user doesn't allow it any more.</summary>
    Unauthorized,
}

/// <summary>What IGeolocation.ListeningFailed tells.</summary>
/// <param name="error">Why no position comes.</param>
public sealed class GeolocationListeningFailedEventArgs(GeolocationError error) : EventArgs
{
    /// <summary>Why no position comes.</summary>
    public GeolocationError Error { get; } = error;
}
