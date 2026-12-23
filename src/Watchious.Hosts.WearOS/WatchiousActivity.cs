using Android.App;
using Android.Content.PM;
using Android.OS;

namespace Watchious.Hosts.WearOS;

// Shows the process's app (WatchiousProcess) while the activity lasts.
public abstract class WatchiousActivity : Activity
{
    private ComposeWatchiousHost? _host;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _host = new ComposeWatchiousHost(this);
        SetContentView(_host.View);
    }

    protected override void OnStart()
    {
        if (_host is not null)
        {
            // Before base.OnStart, which tells IAppLifecycle that the activity has started.
            WatchiousProcess.Show(this, _host, ReadInspectorUrl());
        }

        base.OnStart();
    }

    // adb shell am start -n <app>/<activity> --es watchious_inspector http://localhost:5292/inspector/app, after
    // adb reverse tcp:5292 tcp:5292. Only debuggable builds take it: the launcher activity is exported, so any app
    // could otherwise point it at a server of its own and read the app's screens.
    private Uri? ReadInspectorUrl()
    {
        var url = Intent?.GetStringExtra("watchious_inspector");
        return ComposeWatchiousHost.IsDebuggable && Uri.TryCreate(url, UriKind.Absolute, out var inspectorUrl) ? inspectorUrl : null;
    }

    // Android 12L and older deliver the back button here; newer versions deliver it to the host's
    // OnBackInvokedCallback, so this override isn't called there.
#pragma warning disable CS0672, CA1422
    public override void OnBackPressed()
    {
        if (_host is not null && _host.HandleBack())
        {
            return;
        }

        base.OnBackPressed();
    }
#pragma warning restore CS0672, CA1422

    // The answers to the permissions Watchious.Essentials asked for (location, notifications).
    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        WatchiousProcess.OnRequestPermissionsResult(requestCode, grantResults);
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
    }

    protected override void OnDestroy()
    {
        if (_host is not null)
        {
            WatchiousProcess.Hide(_host);
            _host.Dispose();
            _host = null;
        }

        base.OnDestroy();
    }
}
