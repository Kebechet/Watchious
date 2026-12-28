using Watchious.Essentials;

namespace Watchious.Samples.Counter;

// Records the user's way, also with the wrist down and while the Walk page is closed.
public sealed class WalkRecorder(IGeolocation geolocation, IAppLifecycle lifecycle, IAmbientMode ambientMode) : IDisposable
{
    // Metres. A position that may be further off would add a way that nobody walked.
    private const double WorstAccuracy = 50;

    private readonly Lock _lock = new();
    private readonly List<Location> _positions = [];

    // On any thread.
    public event EventHandler? Changed;

    public bool IsRunning { get; private set; }

    public double Kilometers { get; private set; }

    // How many of the positions came with the wrist down or behind another app.
    public int PositionsOffScreen { get; private set; }

    public GeolocationError? Problem { get; private set; }

    public IReadOnlyList<Location> Positions
    {
        get
        {
            lock (_lock)
            {
                return [.. _positions];
            }
        }
    }

    // False when the watch finds no position.
    public async Task<bool> StartAsync(bool isPlain = false)
    {
        lock (_lock)
        {
            _positions.Clear();
            Kilometers = 0;
            PositionsOffScreen = 0;
            Problem = null;
        }

        geolocation.LocationChanged += OnLocationChanged;
        geolocation.ListeningFailed += OnListeningFailed;
        try
        {
            IsRunning = await geolocation.StartListeningForegroundAsync(new GeolocationListeningRequest
            {
                DesiredAccuracy = GeolocationAccuracy.Best,
                Background = isPlain ? null : new BackgroundListening { Text = "On a walk", Route = Routes.Walk() },
            });
        }
        finally
        {
            if (!IsRunning)
            {
                Unsubscribe();
            }
        }

        return IsRunning;
    }

    public void Stop()
    {
        if (!IsRunning)
        {
            return;
        }

        geolocation.StopListeningForeground();
        Unsubscribe();
        IsRunning = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        Stop();
    }

    private void Unsubscribe()
    {
        geolocation.LocationChanged -= OnLocationChanged;
        geolocation.ListeningFailed -= OnListeningFailed;
    }

    private void OnLocationChanged(object? sender, GeolocationLocationChangedEventArgs e)
    {
        if (e.Location.Accuracy > WorstAccuracy)
        {
            return;
        }

        lock (_lock)
        {
            Problem = null;
            if (_positions.Count > 0)
            {
                Kilometers += _positions[^1].CalculateDistance(e.Location, DistanceUnits.Kilometers);
            }

            _positions.Add(e.Location);
            if (lifecycle.State != AppState.Active || ambientMode.IsAmbient)
            {
                PositionsOffScreen++;
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnListeningFailed(object? sender, GeolocationListeningFailedEventArgs e)
    {
        Problem = e.Error;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
