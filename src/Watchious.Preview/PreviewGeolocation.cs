using Microsoft.Extensions.Logging;
using Watchious.Essentials;
using Watchious.Hosts.WearOS.Essentials;

namespace Watchious.Preview;

// The positions of the simulated watch's user, as a watch with a GPS finds them, or in live mode the watch's own.
internal sealed class PreviewGeolocation(
    PreviewWatch watch,
    SimulatedMovement movement,
    IPermissions permissions,
    WatchEvents events,
    TimeProvider clock,
    bool hasBackgroundLocation,
    ILogger log) : IGeolocation, IDisposable
{
    // The live host's name for it (LiveWatch).
    private const string Feature = "Location";
    // As often as a GPS finds one.
    private static readonly TimeSpan GpsInterval = TimeSpan.FromSeconds(1);
    // Of a position that the user allowed only approximately: about two kilometres.
    private const double ApproximateDegrees = 0.02;
    private const double ApproximateAccuracy = 2000;

    private readonly Lock _lock = new();
    private SwitchedSource? _listening;
    private Location? _last;

    public event EventHandler<GeolocationLocationChangedEventArgs>? LocationChanged;

    public event EventHandler<GeolocationListeningFailedEventArgs>? ListeningFailed;

    public bool IsSupported => watch.Find(Feature) != FeatureSource.Missing;

    public bool HasGps => watch.Find(Feature) == FeatureSource.Simulated || watch.Find("Gps") == FeatureSource.Watch;

    public bool IsListeningForeground => _listening is not null;

    public async Task<Location?> GetLastKnownLocationAsync()
    {
        await EnsureAllowedAsync();
        if (watch.Find(Feature) == FeatureSource.Watch)
        {
            return await watch.Live!.GetLastKnownLocationAsync();
        }

        return FindProblem() is null ? Locate(GeolocationAccuracy.Default) : _last;
    }

    public async Task<Location?> GetLocationAsync(GeolocationRequest? request = null, CancellationToken cancellationToken = default)
    {
        request ??= new GeolocationRequest();
        await EnsureAllowedAsync();
        if (watch.Find(Feature) == FeatureSource.Watch)
        {
            return await watch.Live!.GetLocationAsync(request, cancellationToken);
        }

        var start = clock.GetTimestamp();
        while (FindProblem() is not null)
        {
            var timeLeft = request.Timeout - clock.GetElapsedTime(start);
            if (timeLeft <= TimeSpan.Zero)
            {
                return null;
            }

            await Task.Delay(timeLeft < GpsInterval ? timeLeft : GpsInterval, clock, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Locate(request.DesiredAccuracy);
    }

    public async Task<bool> StartListeningForegroundAsync(GeolocationListeningRequest request)
    {
        if (request.Background is not null && !hasBackgroundLocation)
        {
            throw BackgroundListeningRules.NotDeclared();
        }

        await EnsureAllowedAsync();
        LivePositions? own = null;
        lock (_lock)
        {
            if (_listening is not null)
            {
                throw new InvalidOperationException("Already listening for location updates; call StopListeningForeground first.");
            }

            _listening = new SwitchedSource(watch, () =>
            {
                if (watch.Find(Feature) != FeatureSource.Watch)
                {
                    return IsSupported ? Simulate(request) : null;
                }

                if (request.Background is not null)
                {
                    log.LogInformation("In live mode the watch finds its position only while the app is on its screen.");
                }

                var positions = watch.Live!.ListenToPositions(request, CreateTimeout(request), SkipTooEarly(request.MinimumTime), OnListeningFailed);
                if (IsListeningForeground)
                {
                    _ = ReportRefusalAsync(positions);
                }
                else
                {
                    own = positions;
                }

                return positions;
            });
        }

        if (own is null)
        {
            return true;
        }

        try
        {
            var isStarted = await own.IsStarted;
            if (!isStarted)
            {
                StopListeningForeground();
            }

            return isStarted;
        }
        catch (PermissionException)
        {
            StopListeningForeground();
            throw;
        }
    }

    public void StopListeningForeground()
    {
        lock (_lock)
        {
            _listening?.Dispose();
            _listening = null;
        }
    }

    public void Dispose()
    {
        StopListeningForeground();
    }

    // The page has switched to the watch, which the app hasn't asked for the permission.
    private async Task ReportRefusalAsync(LivePositions positions)
    {
        try
        {
            var isStarted = await positions.IsStarted;
            if (!isStarted)
            {
                positions.OnFailed(GeolocationError.PositionUnavailable);
            }
        }
        catch (PermissionException)
        {
            positions.OnFailed(GeolocationError.Unauthorized);
        }
    }

    private PreviewTicker Simulate(GeolocationListeningRequest request)
    {
        GeolocationError? lastProblem = null;
        return new PreviewTicker(clock, request.MinimumTime < GpsInterval ? GpsInterval : request.MinimumTime, () =>
        {
            var problem = FindProblem();
            if (problem is null)
            {
                OnLocationChanged(Locate(request.DesiredAccuracy));
            }
            else if (problem != lastProblem)
            {
                OnListeningFailed(problem.Value);
            }

            lastProblem = problem;
        });
    }

    // An Apple Watch says it by itself.
    private PositionTimeout? CreateTimeout(GeolocationListeningRequest request)
    {
        return watch.Platform == PreviewPlatform.WearOS
            ? new PositionTimeout(request.MinimumTime, request.MaximumDelay, clock, () => OnListeningFailed(GeolocationError.PositionUnavailable))
            : null;
    }

    // Core Location has no minimum time between updates, as WatchOSGeolocation says.
    private Action<Location> SkipTooEarly(TimeSpan minimumTime)
    {
        if (watch.Platform == PreviewPlatform.WearOS)
        {
            return OnLocationChanged;
        }

        var lastDelivered = DateTimeOffset.MinValue;
        return location =>
        {
            if (location.Timestamp - lastDelivered >= minimumTime)
            {
                lastDelivered = location.Timestamp;
                OnLocationChanged(location);
            }
        };
    }

    private void OnLocationChanged(Location location)
    {
        events.Raise(LocationChanged, this, new GeolocationLocationChangedEventArgs(location));
    }

    private void OnListeningFailed(GeolocationError error)
    {
        if (!IsListeningForeground)
        {
            return;
        }

        events.Raise(ListeningFailed, this, new GeolocationListeningFailedEventArgs(error));
    }

    private Task EnsureAllowedAsync()
    {
        if (!IsSupported)
        {
            throw new FeatureNotSupportedException("The watch can't find its position, or the app's project lacks the usage description that it needs.");
        }

        return permissions.EnsureAllowedAsync<Permissions.LocationWhenInUse>("The user didn't allow location.");
    }

    // What the page says now, which the user may have changed since the app asked.
    private GeolocationError? FindProblem()
    {
        var settings = watch.Settings;
        return settings.PermissionAnswer is PermissionStatus.Denied or PermissionStatus.Restricted ? GeolocationError.Unauthorized
            : settings.PermissionAnswer == PermissionStatus.Disabled || !settings.IsPositionFound ? GeolocationError.PositionUnavailable
            : null;
    }

    private Location Locate(GeolocationAccuracy accuracy)
    {
        var location = movement.Read().ToLocation(clock.GetUtcNow(), Radius(accuracy));
        _last = watch.Settings.PermissionAnswer == PermissionStatus.Limited
            ? new Location(Approximate(location.Latitude), Approximate(location.Longitude), location.Timestamp) { Accuracy = ApproximateAccuracy }
            : location;
        return _last;
    }

    private static double Approximate(double degrees)
    {
        return Math.Round(degrees / ApproximateDegrees) * ApproximateDegrees;
    }

    // In metres. The position itself is always exact.
    private static double Radius(GeolocationAccuracy accuracy)
    {
        return accuracy switch
        {
            GeolocationAccuracy.High or GeolocationAccuracy.Best => 5,
            GeolocationAccuracy.Low => 100,
            GeolocationAccuracy.Lowest => 1000,
            _ => 30,
        };
    }
}
