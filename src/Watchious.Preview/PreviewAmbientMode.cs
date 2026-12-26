using Watchious.Essentials;

namespace Watchious.Preview;

// The always-on screen that the page's switch turns on.
internal sealed class PreviewAmbientMode : IAmbientMode, IDisposable
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(1);

    private readonly PreviewWatch _watch;
    private readonly WatchEvents _events;
    private readonly TimeProvider _time;
    private ITimer? _ticking;

    public PreviewAmbientMode(PreviewWatch watch, WatchEvents events, TimeProvider time)
    {
        _watch = watch;
        _events = events;
        _time = time;
        watch.SettingsChanged += OnSettingsChanged;
        // The app has asked for this service, so it uses it.
        watch.Live?.ObserveAmbient();
        FollowTime();
    }

    public event EventHandler<AmbientModeChangedEventArgs>? AmbientModeChanged;

    public event EventHandler? AmbientTick;

    public bool IsSupported => true;

    public bool IsAmbient => _watch.Settings.IsAmbient;

    public void Dispose()
    {
        _watch.SettingsChanged -= OnSettingsChanged;
        _ticking?.Dispose();
    }

    private void OnSettingsChanged(PreviewSettings previous)
    {
        if (previous.IsAmbient == IsAmbient)
        {
            return;
        }

        FollowTime();
        _events.Raise(AmbientModeChanged, this, new AmbientModeChangedEventArgs(IsAmbient));
    }

    private void FollowTime()
    {
        _ticking?.Dispose();
        _ticking = IsAmbient ? _time.CreateTimer(_ => _events.Raise(AmbientTick, this), null, TickInterval, TickInterval) : null;
    }
}
