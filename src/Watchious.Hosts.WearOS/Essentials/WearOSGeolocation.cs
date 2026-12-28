using Android;
using Android.Content;
using Android.Content.PM;
using Android.Locations;
using Android.OS;
using Watchious.Essentials;
using AndroidLocation = Android.Locations.Location;
using Location = Watchious.Essentials.Location;

namespace Watchious.Hosts.WearOS.Essentials;

// Android's LocationManager. The fused provider (which may use the phone's position) serves most requests; High and Best prefer
// the watch's own GPS when it has one. Balanced accuracy (Default, Medium) doesn't turn GPS on, so away from its phone and Wi-Fi
// a watch may find no position for it.
// Google recommends the FusedLocationProviderClient of Play services for a watch. The fused provider is the same service of
// theirs (its entry in `dumpsys location` names com.google.android.gms), without a dependency.
internal sealed class WearOSGeolocation(
    Context context, IPermissions permissions, WearOSBackgroundLocation background, WatchEvents events, TimeProvider clock) : IGeolocation, IDisposable
{
    private const string FusedProvider = "fused";

    private readonly LocationManager _manager = (LocationManager)context.GetSystemService(Context.LocationService)!;
    private readonly Lock _lock = new();
    private Listening? _listening;

    // The passive provider, which every device lists, only passes on positions other apps asked for.
    public bool IsSupported => HasFusedProvider || _manager.AllProviders.Any(provider => provider != LocationManager.PassiveProvider);

    public bool HasGps => context.PackageManager!.HasSystemFeature(PackageManager.FeatureLocationGps);

    public bool IsListeningForeground => _listening is not null;

    // Android 11 has it too, but lists it nowhere.
    private bool HasFusedProvider => OperatingSystem.IsAndroidVersionAtLeast(31)
        ? _manager.AllProviders.Contains(FusedProvider)
        : _manager.GetProvider(FusedProvider) is not null;

    public event EventHandler<GeolocationLocationChangedEventArgs>? LocationChanged;

    public event EventHandler<GeolocationListeningFailedEventArgs>? ListeningFailed;

    public async Task<Location?> GetLastKnownLocationAsync()
    {
        await EnsureAllowedAsync();
        var latest = GetEnabledProviders()
            .Select(_manager.GetLastKnownLocation)
            .Where(location => location is not null)
            .MaxBy(location => location!.Time);
        return latest is null ? null : ToLocation(latest);
    }

    public async Task<Location?> GetLocationAsync(GeolocationRequest? request = null, CancellationToken cancellationToken = default)
    {
        request ??= new GeolocationRequest();
        await EnsureAllowedAsync();
        var provider = ChooseProvider(request.DesiredAccuracy);
        if (provider is null)
        {
            return null;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(request.Timeout);
        using var signal = new CancellationSignal();
        var result = new TaskCompletionSource<Location?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var consumer = new LocationConsumer(result);
        using var listener = new Listener(position => result.TrySetResult(ToLocation(position)), () => result.TrySetResult(null), () => { });
        await using var registration = timeout.Token.Register(signal.Cancel);
        try
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(31))
            {
                using var locationRequest = new LocationRequest.Builder(0).SetQuality((int)Quality(request.DesiredAccuracy)).Build();
                _manager.GetCurrentLocation(provider, locationRequest, signal, context.MainExecutor!, consumer);
            }
            else if (provider != FusedProvider)
            {
                _manager.GetCurrentLocation(provider, signal, context.MainExecutor!, consumer);
            }
            else
            {
                RequestUpdates(provider, request.DesiredAccuracy, TimeSpan.Zero, TimeSpan.Zero, listener);
            }
        }
        catch (Java.Lang.SecurityException exception)
        {
            throw NotAllowed(exception);
        }

        await using var resultOnTimeout = timeout.Token.Register(() => result.TrySetResult(null));
        var location = await result.Task;
        _manager.RemoveUpdates(listener);
        cancellationToken.ThrowIfCancellationRequested();
        return location;
    }

    public async Task<bool> StartListeningForegroundAsync(GeolocationListeningRequest request)
    {
        if (request.Background is not null && !background.IsDeclared)
        {
            throw BackgroundListeningRules.NotDeclared();
        }

        await EnsureAllowedAsync();
        var provider = ChooseProvider(request.DesiredAccuracy);
        if (provider is null)
        {
            return false;
        }

        ThrowIfListening();
        if (request.Background is not null)
        {
            await background.StartAsync(request.Background.Text, request.Background.Route);
        }

        lock (_lock)
        {
            ThrowIfListening();
            var listening = new Listening(context, _manager, provider, request, clock, OnLocationChanged, OnPositionUnavailable);
            try
            {
                RequestUpdates(provider, request.DesiredAccuracy, request.MinimumTime, request.MaximumDelay, listening.Listener);
            }
            catch (Java.Lang.SecurityException exception)
            {
                listening.Dispose();
                background.Stop();
                throw NotAllowed(exception);
            }

            _listening = listening;
        }

        return true;
    }

    public void StopListeningForeground()
    {
        lock (_lock)
        {
            if (_listening is null)
            {
                return;
            }

            _manager.RemoveUpdates(_listening.Listener);
            _listening.Dispose();
            _listening = null;
            background.Stop();
        }
    }

    public void Dispose()
    {
        StopListeningForeground();
    }

    private void ThrowIfListening()
    {
        if (IsListeningForeground)
        {
            throw new InvalidOperationException("Already listening for location updates; call StopListeningForeground first.");
        }
    }

    private Task EnsureAllowedAsync()
    {
        return permissions.EnsureAllowedAsync<Permissions.LocationWhenInUse>("The user didn't allow location.");
    }

    // Only approximate location allowed, while the request picked the GPS provider, which needs precise location.
    private static PermissionException NotAllowed(Java.Lang.SecurityException exception)
    {
        return new PermissionException($"The app isn't allowed this location provider: {exception.Message}");
    }

    private string? ChooseProvider(GeolocationAccuracy accuracy)
    {
        string[] preferred = accuracy is GeolocationAccuracy.High or GeolocationAccuracy.Best
            ? [LocationManager.GpsProvider, FusedProvider, LocationManager.NetworkProvider]
            : [FusedProvider, LocationManager.NetworkProvider, LocationManager.GpsProvider];
        return preferred.FirstOrDefault(GetEnabledProviders().Contains);
    }

    private List<string> GetEnabledProviders()
    {
        List<string> providers = [.. _manager.GetProviders(true)];
        if (!OperatingSystem.IsAndroidVersionAtLeast(31) && HasFusedProvider)
        {
            providers.Add(FusedProvider);
        }

        return providers;
    }

    // Android 11 gives the fused provider to a request by criteria, and takes no other one at a chosen accuracy.
    private void RequestUpdates(string provider, GeolocationAccuracy accuracy, TimeSpan interval, TimeSpan maximumDelay, Listener listener)
    {
        var milliseconds = (long)interval.TotalMilliseconds;
        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            using var request = new LocationRequest.Builder(milliseconds)
                .SetQuality((int)Quality(accuracy))
                .SetMaxUpdateDelayMillis((long)maximumDelay.TotalMilliseconds)
                .Build();
            _manager.RequestLocationUpdates(provider, request, context.MainExecutor!, listener);
        }
        else if (provider == FusedProvider)
        {
            using var criteria = new Criteria();
            if (accuracy is not (GeolocationAccuracy.Lowest or GeolocationAccuracy.Low))
            {
                criteria.Accuracy = accuracy is GeolocationAccuracy.High or GeolocationAccuracy.Best ? Accuracy.Fine : Accuracy.Coarse;
            }

            _manager.RequestLocationUpdates(milliseconds, 0f, criteria, context.MainExecutor!, listener);
        }
        else
        {
            _manager.RequestLocationUpdates(provider, milliseconds, 0f, listener, Looper.MainLooper);
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("android31.0")]
    private static LocationRequestQuality Quality(GeolocationAccuracy accuracy)
    {
        return accuracy switch
        {
            GeolocationAccuracy.High or GeolocationAccuracy.Best => LocationRequestQuality.HighAccuracy,
            GeolocationAccuracy.Lowest or GeolocationAccuracy.Low => LocationRequestQuality.LowPower,
            _ => LocationRequestQuality.BalancedPowerAccuracy,
        };
    }

    private void OnLocationChanged(AndroidLocation location)
    {
        events.Raise(LocationChanged, this, new GeolocationLocationChangedEventArgs(ToLocation(location)));
    }

    private void OnPositionUnavailable()
    {
        if (!IsListeningForeground)
        {
            return;
        }

        events.Raise(ListeningFailed, this, new GeolocationListeningFailedEventArgs(GeolocationError.PositionUnavailable));
    }

    private static Location ToLocation(AndroidLocation location)
    {
        return new Location(location.Latitude, location.Longitude, DateTimeOffset.FromUnixTimeMilliseconds(location.Time))
        {
            Altitude = location.HasAltitude ? location.Altitude : null,
            Accuracy = location.HasAccuracy ? location.Accuracy : null,
            VerticalAccuracy = location.HasVerticalAccuracy ? location.VerticalAccuracyMeters : null,
            Speed = location.HasSpeed ? location.Speed : null,
            Course = location.HasBearing ? location.Bearing : null,
        };
    }

    private sealed class LocationConsumer(TaskCompletionSource<Location?> result) : Java.Lang.Object, Java.Util.Functions.IConsumer
    {
        public void Accept(Java.Lang.Object? value)
        {
            var location = value as AndroidLocation;
            result.TrySetResult(location is null ? null : ToLocation(location));
        }
    }

    private sealed class Listening : IDisposable
    {
        private readonly Context _context;
        private readonly LocationManager _manager;
        private readonly string _provider;
        private readonly Action<AndroidLocation> _changed;
        private readonly Action _unavailable;
        private readonly PositionTimeout _timeout;
        private readonly ScreenOnReceiver? _screenOn;

        public Listening(
            Context context,
            LocationManager manager,
            string provider,
            GeolocationListeningRequest request,
            TimeProvider clock,
            Action<AndroidLocation> changed,
            Action unavailable)
        {
            _context = context;
            _manager = manager;
            _provider = provider;
            _changed = changed;
            _unavailable = unavailable;
            _timeout = new PositionTimeout(request.MinimumTime, request.MaximumDelay, clock, unavailable);
            Listener = new Listener(OnLocationChanged, OnProviderDisabled, _timeout.Restart);
            if (OperatingSystem.IsAndroidVersionAtLeast(31) && request.MaximumDelay > TimeSpan.Zero)
            {
                _screenOn = new ScreenOnReceiver(Flush);
                using var filter = new IntentFilter(Intent.ActionScreenOn);
                context.RegisterReceiver(_screenOn, filter);
            }
        }

        public Listener Listener { get; }

        public void Dispose()
        {
            if (_screenOn is not null)
            {
                _context.UnregisterReceiver(_screenOn);
                _screenOn.Dispose();
            }

            _timeout.Dispose();
            Listener.Dispose();
        }

        private void OnLocationChanged(AndroidLocation location)
        {
            _timeout.Restart();
            _changed(location);
        }

        private void OnProviderDisabled()
        {
            _timeout.Stop();
            _unavailable();
        }

        // The screen also comes on when the watch leaves its always-on screen.
        private void Flush()
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(31))
            {
                _manager.RequestFlush(_provider, Listener, 0);
            }
        }
    }

    private sealed class ScreenOnReceiver(Action screenOn) : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent)
        {
            screenOn();
        }
    }

    private sealed class Listener(Action<AndroidLocation> changed, Action disabled, Action enabled) : Java.Lang.Object, ILocationListener
    {
        public void OnLocationChanged(AndroidLocation location)
        {
            changed(location);
        }

        public void OnProviderDisabled(string provider)
        {
            disabled();
        }

        public void OnProviderEnabled(string provider)
        {
            enabled();
        }

        public void OnStatusChanged(string? provider, Availability status, Bundle? extras)
        {
        }
    }
}
