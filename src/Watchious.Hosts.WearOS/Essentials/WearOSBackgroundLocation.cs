using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// A foreground service of the type location. It keeps the process running, and started while the app is on the screen it lets the app
// have the location that the user allowed only while the app is used:
// https://developer.android.com/develop/background-work/services/fgs/restrictions-bg-start#wiu-restrictions
// Watchious.Sdk declares it in the manifest of an app with WatchiousBackgroundLocation.
internal sealed class WearOSBackgroundLocation(Context context, IPermissions permissions, WatchiousTexts texts)
{
    private readonly Lock _lock = new();
    private BackgroundListening _listening = new();
    private TaskCompletionSource? _start;

    public bool IsDeclared { get; } = FindService(context);

    public async Task StartAsync(BackgroundListening listening)
    {
        // Without the permission it runs, but the watch face doesn't show it.
        await permissions.RequestAsync<Permissions.PostNotifications>();
        Task started;
        lock (_lock)
        {
            // Of two callers at once both wait for the same service, and the second then learns that the app already listens.
            if (_start is null || _start.Task.IsCompleted)
            {
                _listening = listening;
                _start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            started = _start.Task;
        }

        try
        {
            // Not StartForegroundService, after which Android ends an app whose service it then refuses.
            using var intent = CreateIntent();
            context.StartService(intent);
        }
        catch (Java.Lang.IllegalStateException exception)
        {
            throw new InvalidOperationException("Android lets the location go on in the background only when the listening starts while the app is on the screen.", exception);
        }

        await started;
    }

    public void Stop()
    {
        if (!IsDeclared)
        {
            return;
        }

        using var intent = CreateIntent();
        context.StopService(intent);
    }

    // Main thread. Returns the notification to run with.
    public Notification OnServiceStarting()
    {
        return WearOSSessionNotifications.CreateOngoing(context, texts, _listening);
    }

    public void OnServiceStarted()
    {
        _start?.TrySetResult();
    }

    public void OnServiceFailed(Exception exception)
    {
        _start?.TrySetException(new InvalidOperationException($"Android didn't let the location go on in the background: {exception.Message}", exception));
    }

    private Intent CreateIntent()
    {
        return new Intent(context, typeof(WatchiousLocationService));
    }

    private static bool FindService(Context context)
    {
        using var service = new ComponentName(context, Java.Lang.Class.FromType(typeof(WatchiousLocationService)));
        try
        {
            _ = OperatingSystem.IsAndroidVersionAtLeast(33)
                ? context.PackageManager!.GetServiceInfo(service, PackageManager.ComponentInfoFlags.Of(0))
                : context.PackageManager!.GetServiceInfo(service, 0);
            return true;
        }
        catch (PackageManager.NameNotFoundException)
        {
            return false;
        }
    }
}

// Declared by Watchious.Sdk.BackgroundLocation.targets under this name.
[Register("com/kebechet/watchious/WatchiousLocationService")]
internal sealed class WatchiousLocationService : Service
{
    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        var location = WatchiousProcess.BackgroundLocation;
        if (location is null)
        {
            StopSelf(startId);
            return StartCommandResult.NotSticky;
        }

        try
        {
            StartForeground(WearOSSessionNotifications.LocationId, location.OnServiceStarting());
            location.OnServiceStarted();
        }
        catch (Exception exception) when (exception is Java.Lang.SecurityException or Java.Lang.IllegalStateException or Java.Lang.IllegalArgumentException)
        {
            location.OnServiceFailed(exception);
            StopSelf(startId);
        }

        // A process that Android ended has nobody left who listens.
        return StartCommandResult.NotSticky;
    }

    public override IBinder? OnBind(Intent? intent)
    {
        return null;
    }
}
