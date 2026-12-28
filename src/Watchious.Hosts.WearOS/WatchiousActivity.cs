using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using Android.Views;
using Watchious.Hosts.WearOS.Essentials;

namespace Watchious.Hosts.WearOS;

/// <summary>Shows the process's app (WatchiousProcess) while the activity lasts.</summary>
public abstract class WatchiousActivity : Activity
{
    /// <summary>The route of the page to open, as a string extra of the intent.</summary>
    /// <remarks>
    /// Android code that brings the user to the app (a Tile, a complication) sets it. The other way is a link as the intent's
    /// data.
    /// </remarks>
    public const string RouteExtra = "watchious_route";

    private const string StateKey = "watchious_saved_state";

    private readonly string _language = WearOSLanguage.Current;

    private ComposeWatchiousHost? _host;

    /// <inheritdoc />
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _host = new ComposeWatchiousHost(this);
        SetContentView(_host.View);
        // An activity that Android creates again gets the intent of the first one, whose page the app has already opened.
        if (savedInstanceState is null)
        {
            HandleIntent(Intent);
        }
        else
        {
            WatchiousProcess.RestoreState(savedInstanceState.GetString(StateKey));
        }

        WatchiousProcess.CallExtensions(extension => extension.OnCreate(this, savedInstanceState));
    }

    /// <inheritdoc />
    protected override void OnStart()
    {
        if (_host is not null)
        {
            // Before base.OnStart, which tells IAppLifecycle that the activity has started.
            WatchiousProcess.Show(this, _host, ReadInspectorUrl());
        }

        base.OnStart();
    }

    /// <inheritdoc />
    protected override void OnStop()
    {
        base.OnStop();
        WatchiousProcess.OnActivityStopped(this);
    }

    /// <inheritdoc />
    // The pages again in the watch's new language. An activity says itself which changes it handles, and Watchious's template
    // names the locale among them.
    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        if (WearOSLanguage.Current != _language)
        {
            Recreate();
        }
    }

    /// <inheritdoc />
    // Android calls it when the activity isn't on the screen any more, and gives the bundle back if it ends the process and
    // the user comes back to the app.
    protected override void OnSaveInstanceState(Bundle outState)
    {
        base.OnSaveInstanceState(outState);
        if (_host is not null)
        {
            outState.PutString(StateKey, WatchiousProcess.SaveState(_host));
        }
    }

    // The activity is exported, so any app can send it an intent: WatchiousApp opens only the app's own pages, and
    // WearOSNotificationIntents reads only the app's own notifications.
    private void HandleIntent(Intent? intent)
    {
        // Opened from the recent apps, an activity gets the intent it was first opened with once more.
        if (intent is null || intent.Flags.HasFlag(ActivityFlags.LaunchedFromHistory))
        {
            return;
        }

        var route = intent.GetStringExtra(RouteExtra) ?? intent.DataString;
        if (!string.IsNullOrEmpty(route))
        {
            WatchiousProcess.OpenRoute(route);
        }

        var response = WearOSNotificationIntents.Read(this, intent);
        if (response is not null)
        {
            _ = WatchiousProcess.HandleNotificationAsync(response);
        }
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
    /// <inheritdoc />
    public override void OnBackPressed()
    {
        if (_host is not null && _host.HandleBack())
        {
            return;
        }

        base.OnBackPressed();
    }
#pragma warning restore CS0672, CA1422

    /// <inheritdoc />
    public override bool DispatchKeyEvent(KeyEvent? e)
    {
        return (e is not null && WatchiousProcess.OnKey(e)) || base.DispatchKeyEvent(e);
    }

    /// <inheritdoc />
    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        // The answers to the permissions Watchious.Essentials asked for (location, notifications) go only to it.
        if (!WatchiousProcess.OnRequestPermissionsResult(requestCode, grantResults))
        {
            WatchiousProcess.CallExtensions(extension => extension.OnRequestPermissionsResult(this, requestCode, permissions, grantResults));
        }
    }

    /// <inheritdoc />
    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        if (intent is not null)
        {
            HandleIntent(intent);
            WatchiousProcess.CallExtensions(extension => extension.OnNewIntent(this, intent));
        }
    }

    /// <inheritdoc />
    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (_host is not null && _host.HandleActivityResult(requestCode, data))
        {
            return;
        }

        if (!WatchiousProcess.OnActivityResult(requestCode, resultCode, data))
        {
            WatchiousProcess.CallExtensions(extension => extension.OnActivityResult(this, requestCode, resultCode, data));
        }
    }

    /// <inheritdoc />
    protected override void OnDestroy()
    {
        if (_host is not null)
        {
            WatchiousProcess.CallExtensions(extension => extension.OnDestroy(this));
            WatchiousProcess.Hide(_host);
            _host.Dispose();
            _host = null;
        }

        base.OnDestroy();
    }
}
