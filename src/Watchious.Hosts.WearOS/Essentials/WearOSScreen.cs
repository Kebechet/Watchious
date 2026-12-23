using Android.App;

namespace Watchious.Hosts.WearOS.Essentials;

// The activity that shows the app now, or none. The app's services live as long as the process and an activity doesn't, so
// what needs one asks here each time, and nothing keeps a destroyed one. Main thread, except reading Activity.
internal sealed class WearOSScreen
{
    private volatile Activity? _activity;

    public Activity? Activity => _activity;

    public event Action<Activity?>? ActivityChanged;

    public void SetActivity(Activity? activity)
    {
        _activity = activity;
        ActivityChanged?.Invoke(activity);
    }
}
