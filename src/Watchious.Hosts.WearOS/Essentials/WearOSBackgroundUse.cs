using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// A foreground service for something that goes on off the screen. It keeps the process running, and started while the app is on the
// screen it lets the app have what the user allowed only while the app is used, such as the location:
// https://developer.android.com/develop/background-work/services/fgs/restrictions-bg-start#wiu-restrictions
// Watchious.Sdk declares the service in the manifest of an app whose project allows it.
internal abstract class WearOSBackgroundUse(Context context, IPermissions permissions, Type service, string use)
{
    private readonly Lock _lock = new();
    private (string? Text, string? Route) _shown;
    private TaskCompletionSource? _start;

    public bool IsDeclared { get; } = FindService(context, service);

    public abstract int NotificationId { get; }

    public async Task StartAsync(string? text, string? route)
    {
        // Without the permission it runs, but the watch face doesn't show it.
        await permissions.RequestAsync<Permissions.PostNotifications>();
        Task started;
        lock (_lock)
        {
            // Of two callers at once both wait for the same service, and the second then learns that the first one was faster.
            if (_start is null || _start.Task.IsCompleted)
            {
                _shown = (text, route);
                _start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            started = _start.Task;
        }

        try
        {
            // Not StartForegroundService, after which Android ends an app whose service it then refuses.
            using var intent = new Intent(context, service);
            context.StartService(intent);
        }
        catch (Java.Lang.IllegalStateException exception)
        {
            throw new InvalidOperationException($"Android lets {use} go on in the background only when it starts while the app is on the screen.", exception);
        }

        await started;
    }

    public void Stop()
    {
        if (!IsDeclared)
        {
            return;
        }

        using var intent = new Intent(context, service);
        context.StopService(intent);
    }

    // Main thread. Returns the notification to run with.
    public Notification OnServiceStarting()
    {
        return CreateNotification(_shown.Text, _shown.Route);
    }

    public void OnServiceStarted()
    {
        _start?.TrySetResult();
    }

    public void OnServiceFailed(Exception exception)
    {
        _start?.TrySetException(new InvalidOperationException($"Android didn't let {use} go on in the background: {exception.Message}", exception));
    }

    protected abstract Notification CreateNotification(string? text, string? route);

    private static bool FindService(Context context, Type service)
    {
        using var name = new ComponentName(context, Java.Lang.Class.FromType(service));
        try
        {
            _ = OperatingSystem.IsAndroidVersionAtLeast(33)
                ? context.PackageManager!.GetServiceInfo(name, PackageManager.ComponentInfoFlags.Of(0))
                : context.PackageManager!.GetServiceInfo(name, 0);
            return true;
        }
        catch (PackageManager.NameNotFoundException)
        {
            return false;
        }
    }
}

internal abstract class WatchiousBackgroundService : Service
{
    protected abstract WearOSBackgroundUse? Use { get; }

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        var use = Use;
        if (use is null)
        {
            StopSelf(startId);
            return StartCommandResult.NotSticky;
        }

        try
        {
            StartForeground(use.NotificationId, use.OnServiceStarting());
            use.OnServiceStarted();
        }
        catch (Exception exception) when (exception is Java.Lang.SecurityException or Java.Lang.IllegalStateException or Java.Lang.IllegalArgumentException)
        {
            use.OnServiceFailed(exception);
            StopSelf(startId);
        }

        // A process that Android ended has nobody left who uses it.
        return StartCommandResult.NotSticky;
    }

    public override IBinder? OnBind(Intent? intent)
    {
        return null;
    }
}
