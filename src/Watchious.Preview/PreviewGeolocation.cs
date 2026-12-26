using Watchious.Essentials;

namespace Watchious.Preview;

// The positions of the simulated watch's user, as a watch with a GPS finds them.
internal sealed class PreviewGeolocation(
    PreviewWatch watch, SimulatedMovement movement, IPermissions permissions, WatchEvents events, TimeProvider clock) : IGeolocation, IDisposable
{
    // As often as a GPS finds one.
    private static readonly TimeSpan GpsInterval = TimeSpan.FromSeconds(1);
    // Of a position that the user allowed only approximately: about two kilometres.
    private const double ApproximateDegrees = 0.02;
    private const double ApproximateAccuracy = 2000;

    private readonly Lock _lock = new();
    private PreviewTicker? _listening;
    private Location? _last;

    public event EventHandler<GeolocationLocationChangedEventArgs>? LocationChanged;

    public event EventHandler<GeolocationListeningFailedEventArgs>? ListeningFailed;

    public bool IsSupported => true;

    public bool HasGps => true;

    public bool IsListeningForeground => _listening is not null;

    public async Task<Location?> GetLastKnownLocationAsync()
    {
        await EnsureAllowedAsync();
        return FindProblem() is null ? Locate(GeolocationAccuracy.Default) : _last;
    }

    public async Task<Location?> GetLocationAsync(GeolocationRequest? request = null, CancellationToken cancellationToken = default)
    {
        request ??= new GeolocationRequest();
        await EnsureAllowedAsync();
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
        await EnsureAllowedAsync();
        lock (_lock)
        {
            if (_listening is not null)
            {
                throw new InvalidOperationException("Already listening for location updates; call StopListeningForeground first.");
            }

            GeolocationError? lastProblem = null;
            _listening = new PreviewTicker(clock, request.MinimumTime < GpsInterval ? GpsInterval : request.MinimumTime, () =>
            {
                var problem = FindProblem();
                if (problem is null)
                {
                    events.Raise(LocationChanged, this, new GeolocationLocationChangedEventArgs(Locate(request.DesiredAccuracy)));
                }
                else if (problem != lastProblem)
                {
                    events.Raise(ListeningFailed, this, new GeolocationListeningFailedEventArgs(problem.Value));
                }

                lastProblem = problem;
            });
        }

        return true;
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

    private Task EnsureAllowedAsync()
    {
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
        var now = movement.Read();
        var (point, course) = now.Position;
        var time = clock.GetUtcNow();
        _last = watch.Settings.PermissionAnswer == PermissionStatus.Limited
            ? new Location(Approximate(point.Latitude), Approximate(point.Longitude), time) { Accuracy = ApproximateAccuracy }
            : new Location(point.Latitude, point.Longitude, time)
            {
                Altitude = point.Altitude,
                Accuracy = Radius(accuracy),
                VerticalAccuracy = Radius(accuracy),
                Speed = now.Speed,
                Course = now.Speed == 0 ? null : course,
            };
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
