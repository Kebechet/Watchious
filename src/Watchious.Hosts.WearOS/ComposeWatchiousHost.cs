using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Views;
using Watchious.Hosting;
using Watchious.Hosts.WearOS.Native;

namespace Watchious.Hosts.WearOS;

/// <summary>Shows an app in an activity with Wear OS's own controls, from Compose. WatchiousActivity has one.</summary>
public sealed class ComposeWatchiousHost : Java.Lang.Object, IWatchiousHost, IWatchiousEventListener
{
    // The hosts by activity, for WearOSAmbientMode, which reports the always-on screen of its activity to that
    // activity's host (where every page's background turns black).
    private static readonly ConditionalWeakTable<Activity, WatchiousComposeHost> HostsByActivity = new();

    internal static readonly bool IsDebuggable =
        ((Application.Context.ApplicationInfo?.Flags ?? 0) & ApplicationInfoFlags.Debuggable) != 0;

    private readonly Activity _activity;
    private readonly WatchiousComposeHost _composeHost;
    private readonly ConcurrentQueue<TaskCompletionSource> _pendingBatches = new();
    private WatchiousApp? _app;

    /// <summary>Creates the host with its view.</summary>
    /// <param name="activity">The activity that shows the view.</param>
    public ComposeWatchiousHost(Activity activity)
    {
        _activity = activity;
        _composeHost = new WatchiousComposeHost(activity);
        _composeHost.SetEventListener(this);
        HostsByActivity.AddOrUpdate(activity, _composeHost);
    }

    /// <summary>What the activity shows.</summary>
    public View View => _composeHost.View;

    /// <summary>The user pressed the back button.</summary>
    /// <returns>True when the host or the app's page did something with it.</returns>
    public bool HandleBack()
    {
        return _composeHost.HandleBack();
    }

    /// <summary>The activity got a result, such as what the user wrote with the watch's text input.</summary>
    /// <param name="requestCode">The number of the request.</param>
    /// <param name="data">The result.</param>
    /// <returns>True when the host had asked for it.</returns>
    public bool HandleActivityResult(int requestCode, Intent? data)
    {
        return _composeHost.HandleActivityResult(requestCode, data);
    }

    /// <summary>Shows the app.</summary>
    /// <param name="app">The app.</param>
    /// <returns>A task that ends once the first page is initialized.</returns>
    public Task StartAsync(WatchiousApp app)
    {
        _app = app;
        return app.StartAsync(this);
    }

    /// <inheritdoc />
    // The Kotlin host takes batches from any thread and applies them on the main thread in arrival order.
    public Task ApplyPatches(ReadOnlySpan<byte> patches)
    {
        var applied = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingBatches.Enqueue(applied);
        _composeHost.Render(patches.ToArray());
        return applied.Task;
    }

    /// <summary>The Kotlin host has a batch on the display now.</summary>
    public void OnPatchesApplied()
    {
        if (_pendingBatches.TryDequeue(out var applied))
        {
            applied.TrySetResult();
        }
    }

    /// <summary>The Kotlin host couldn't apply a batch.</summary>
    /// <param name="error">Why.</param>
    public void OnPatchesFailed(string error)
    {
        if (_pendingBatches.TryDequeue(out var applied))
        {
            applied.TrySetException(new InvalidOperationException(error));
        }
    }

    /// <inheritdoc />
    public void ReportError(Exception exception)
    {
        _composeHost.ShowError(IsDebuggable ? exception.ToString() : null);
    }

    /// <summary>The user did something with a control, or a native view raised an event.</summary>
    /// <param name="eventHandlerId">The number that the host got with the event.</param>
    /// <param name="eventName">The event's name.</param>
    /// <param name="value">What the control sends with it, or null.</param>
    public void OnEvent(long eventHandlerId, string eventName, string? value)
    {
        if (_app is null)
        {
            return;
        }

        _ = DispatchEventAsync(_app, (ulong)eventHandlerId, eventName, value);
    }

    internal static void SetAmbient(Activity activity, bool isAmbient)
    {
        if (HostsByActivity.TryGetValue(activity, out var composeHost))
        {
            composeHost.SetAmbient(isAmbient);
        }
    }

    internal static void UpdateAmbient(Activity activity)
    {
        if (HostsByActivity.TryGetValue(activity, out var composeHost))
        {
            composeHost.UpdateAmbient();
        }
    }

    // Another activity shows the app now, and this one's controls belong to no page any more.
    internal void Detach()
    {
        _app = null;
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _composeHost.SetEventListener(null);
            HostsByActivity.Remove(_activity);
            _app = null;
        }

        base.Dispose(disposing);
    }

    private static async Task DispatchEventAsync(WatchiousApp app, ulong eventHandlerId, string eventName, string? value)
    {
        try
        {
            await app.DispatchEventAsync(eventHandlerId, eventName, value);
        }
        catch (Exception exception)
        {
            app.ReportError(exception);
        }
    }
}
