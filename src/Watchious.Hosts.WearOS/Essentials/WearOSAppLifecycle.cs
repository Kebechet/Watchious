using Android.App;
using Android.OS;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// The state of the activity that shows the app, from its lifecycle callbacks: resumed is Active, started is Inactive,
// stopped is Background, as is an app without an activity. Created with the app, before any activity starts.
internal sealed class WearOSAppLifecycle : Java.Lang.Object, Application.IActivityLifecycleCallbacks, IAppLifecycle
{
    private readonly WearOSScreen _screen;
    private Activity? _activity;

    public WearOSAppLifecycle(WearOSScreen screen)
    {
        _screen = screen;
        screen.ActivityChanged += OnActivityChanged;
    }

    public AppState State { get; private set; } = AppState.Background;

    public event EventHandler<AppStateChangedEventArgs>? StateChanged;

    // Set when the container hands this out, so before anything can subscribe; it doesn't exist yet when this is created.
    public WatchEvents? Events { get; set; }

    public void OnActivityStarted(Activity activity)
    {
        SetState(AppState.Inactive);
    }

    public void OnActivityResumed(Activity activity)
    {
        SetState(AppState.Active);
    }

    public void OnActivityPaused(Activity activity)
    {
        SetState(AppState.Inactive);
    }

    public void OnActivityStopped(Activity activity)
    {
        SetState(AppState.Background);
    }

    public void OnActivityDestroyed(Activity activity)
    {
    }

    public void OnActivityCreated(Activity activity, Bundle? savedInstanceState)
    {
    }

    public void OnActivitySaveInstanceState(Activity activity, Bundle outState)
    {
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _screen.ActivityChanged -= OnActivityChanged;
            _activity?.UnregisterActivityLifecycleCallbacks(this);
            _activity = null;
        }

        base.Dispose(disposing);
    }

    private void OnActivityChanged(Activity? activity)
    {
        _activity?.UnregisterActivityLifecycleCallbacks(this);
        _activity = activity;
        if (activity is null)
        {
            SetState(AppState.Background);
        }

        activity?.RegisterActivityLifecycleCallbacks(this);
    }

    private void SetState(AppState state)
    {
        if (State == state)
        {
            return;
        }

        State = state;
        Events?.Raise(StateChanged, this, new AppStateChangedEventArgs(state));
    }
}
