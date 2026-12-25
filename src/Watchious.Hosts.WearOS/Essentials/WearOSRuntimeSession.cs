using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// A foreground service, which keeps the process running, and a wake lock, without which the processor sleeps with the screen.
// Watchious.Sdk declares the service in the manifest of an app that names a kind of session.
internal sealed class WearOSRuntimeSession : RuntimeSession, IDisposable
{
    private const string KindKey = "watchious_session_kind";
    // How long before its end an alarm says so.
    private static readonly TimeSpan ExpiryWarning = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan OwnAlarmDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ScreenOnTime = TimeSpan.FromSeconds(30);

    private readonly Context _context;
    private readonly WearOSPermissions _permissions;
    private readonly IAppLifecycle _lifecycle;
    private readonly WatchiousTexts _texts;
    private readonly WearOSAlarmVibration _vibration;
    private readonly PowerManager.WakeLock _wakeLock;
    private readonly Timer _expiring;
    private readonly Timer _expired;
    private TaskCompletionSource? _start;

    public WearOSRuntimeSession(Context context, WearOSPermissions permissions, IAppLifecycle lifecycle, IServiceProvider services, WatchEvents events)
        : base(services, events, Path.Combine(context.FilesDir!.AbsolutePath, "Watchious", "session.json"))
    {
        _context = context;
        _permissions = permissions;
        _lifecycle = lifecycle;
        _texts = services.GetRequiredService<WatchiousTexts>();
        _vibration = new WearOSAlarmVibration(context);
        _wakeLock = PowerManager.FromContext(context)!.NewWakeLock(WakeLockFlags.Partial, "watchious:session")!;
        _wakeLock.SetReferenceCounted(false);
        _expiring = new Timer(_ => OnExpiring());
        _expired = new Timer(_ => End(RuntimeSessionEndReason.Expired));
        Kind = ReadKind(context);
    }

    public override RuntimeSessionKind? Kind { get; }

    private AlarmManager Alarms => (AlarmManager)_context.GetSystemService(Context.AlarmService)!;

    public void Dispose()
    {
        _expiring.Dispose();
        _expired.Dispose();
        _vibration.Stop();
        _wakeLock.Release();
    }

    // Android drops an app's alarms when the watch restarts. One whose time has just passed either started this process, and
    // comes by itself, or was missed while the watch was off.
    public async Task RestoreAlarmAsync()
    {
        if (Request?.StartAt <= DateTimeOffset.UtcNow)
        {
            await Task.Delay(OwnAlarmDelay);
        }

        var startAt = Request?.StartAt;
        if (State == RuntimeSessionState.Scheduled && startAt is not null)
        {
            SetAlarm(startAt.Value);
        }
    }

    // Main thread. Returns the notification to run with.
    public Notification OnServiceStarting()
    {
        return WearOSSessionNotifications.CreateOngoing(_context, _texts, Request);
    }

    // Main thread.
    public void OnServiceStarted(bool isAlarm)
    {
        if (!isAlarm)
        {
            _wakeLock.Acquire();
            _start?.TrySetResult();
            return;
        }

        // Ends by itself in case the app doesn't, a little after the timers that it keeps running.
        _wakeLock.Acquire((long)(AlarmDuration + ExpiryWarning).TotalMilliseconds);
        _expiring.Change(AlarmDuration - ExpiryWarning, Timeout.InfiniteTimeSpan);
        _expired.Change(AlarmDuration, Timeout.InfiniteTimeSpan);
    }

    public void OnServiceFailed(Exception exception)
    {
        _start?.TrySetException(new InvalidOperationException($"Android didn't start the session: {exception.Message}", exception));
    }

    // Android limits some types of service, and gives the app a few seconds to stop.
    public void OnServiceTimeout()
    {
        OnExpiring();
        End(RuntimeSessionEndReason.Expired);
    }

    protected override async Task StartPlatformAsync(RuntimeSessionRequest request)
    {
        var canNotify = !OperatingSystem.IsAndroidVersionAtLeast(33) || await _permissions.RequestAnyAsync(Android.Manifest.Permission.PostNotifications);
        if (request.StartAt is not null)
        {
            // The user could neither see the alarm nor stop it.
            if (!canNotify)
            {
                throw new PermissionException("The user didn't allow notifications, through which an alarm rings.");
            }

            if (!WearOSNotificationAlarms.CanBeExact)
            {
                throw new PermissionException("The user hasn't allowed the app to set alarms, which ILocalNotifications.RequestExactAlarmPermissionAsync() asks for.");
            }

            SetAlarm(request.StartAt.Value);
            return;
        }

        // Without the permission the session runs, but the watch face doesn't show it.
        _start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            // Not StartForegroundService, after which Android ends an app whose service it then refuses.
            _context.StartService(new Intent(_context, typeof(WatchiousSessionService)));
        }
        catch (Java.Lang.IllegalStateException exception)
        {
            throw new InvalidOperationException("Android starts a session only while the app is on the screen.", exception);
        }

        await _start.Task;
    }

    protected override void StopPlatform()
    {
        _expiring.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _expired.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _vibration.Stop();
        WearOSSessionNotifications.CancelAlarm(_context);
        var alarm = WatchiousSessionService.CreateAlarmIntent(_context, PendingIntentFlags.NoCreate);
        if (alarm is not null)
        {
            Alarms.Cancel(alarm);
            alarm.Cancel();
        }

        using var service = new Intent(_context, typeof(WatchiousSessionService));
        _context.StopService(service);
        if (_wakeLock.IsHeld)
        {
            _wakeLock.Release();
        }
    }

    protected override void RingPlatform(RuntimeSessionRequest request, HapticFeedback haptic, TimeSpan repeatEvery)
    {
        _vibration.Start(repeatEvery);
        if (_lifecycle.State == AppState.Background)
        {
            WakeScreen();
            WearOSSessionNotifications.ShowAlarm(_context, _texts, request);
        }
        else if (request.Route is not null)
        {
            WatchiousProcess.OpenRoute(request.Route);
        }
    }

    // Wear OS shows a notification that comes with the screen off only when the user raises the wrist at that moment.
    private void WakeScreen()
    {
#pragma warning disable CA1422, CS0618
        using var wakeLock = PowerManager.FromContext(_context)!.NewWakeLock(WakeLockFlags.ScreenBright | WakeLockFlags.AcquireCausesWakeup, "watchious:alarm")!;
#pragma warning restore CA1422, CS0618
        wakeLock.Acquire((long)ScreenOnTime.TotalMilliseconds);
    }

    private void End(RuntimeSessionEndReason reason)
    {
        StopPlatform();
        OnEnded(reason);
    }

    // As the watch's own alarm clock: on time also while the watch dozes, and shown as the next alarm.
    private void SetAlarm(DateTimeOffset startAt)
    {
        using var info = new AlarmManager.AlarmClockInfo(startAt.ToUnixTimeMilliseconds(), WearOSSessionNotifications.CreateOpenIntent(_context, Request));
        Alarms.SetAlarmClock(info, WatchiousSessionService.CreateAlarmIntent(_context, PendingIntentFlags.UpdateCurrent)!);
    }

    private static RuntimeSessionKind? ReadKind(Context context)
    {
        using var service = new ComponentName(context, Java.Lang.Class.FromType(typeof(WatchiousSessionService)));
        try
        {
            var info = OperatingSystem.IsAndroidVersionAtLeast(33)
                ? context.PackageManager!.GetServiceInfo(service, PackageManager.ComponentInfoFlags.Of((long)PackageInfoFlags.MetaData))
                : context.PackageManager!.GetServiceInfo(service, PackageInfoFlags.MetaData);
            return Enum.TryParse<RuntimeSessionKind>(info?.MetaData?.GetString(KindKey), out var kind) ? kind : null;
        }
        catch (PackageManager.NameNotFoundException)
        {
            return null;
        }
    }
}

// Declared by Watchious.Sdk.RuntimeSession.targets under this name, with the type of the app's session.
[Register("com/kebechet/watchious/WatchiousSessionService")]
internal sealed class WatchiousSessionService : Service
{
    private const string AlarmAction = "watchious.session.alarm";
    private const string StopAction = "watchious.session.stop";

    // Null with NoCreate when no alarm is set.
    public static PendingIntent? CreateAlarmIntent(Context context, PendingIntentFlags flags)
    {
        using var intent = new Intent(context, typeof(WatchiousSessionService));
        intent.SetAction(AlarmAction);
        return PendingIntent.GetForegroundService(context, 0, intent, flags | PendingIntentFlags.Immutable);
    }

    public static PendingIntent CreateStopIntent(Context context)
    {
        using var intent = new Intent(context, typeof(WatchiousSessionService));
        intent.SetAction(StopAction);
        return PendingIntent.GetService(context, 0, intent, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;
    }

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        var session = WatchiousProcess.Session;
        if (session is null || intent?.Action == StopAction)
        {
            session?.Stop();
            StopSelf(startId);
            return StartCommandResult.NotSticky;
        }

        try
        {
            StartForeground(WearOSSessionNotifications.OngoingId, session.OnServiceStarting());
        }
        catch (Exception exception) when (exception is Java.Lang.SecurityException or Java.Lang.IllegalStateException or Java.Lang.IllegalArgumentException)
        {
            session.OnServiceFailed(exception);
            StopSelf(startId);
            return StartCommandResult.NotSticky;
        }

        var isAlarm = intent?.Action == AlarmAction;
        session.OnServiceStarted(isAlarm);
        if (isAlarm)
        {
            WatchiousProcess.StartAlarm(session);
        }

        // An alarm whose process ends comes again.
        return isAlarm ? StartCommandResult.RedeliverIntent : StartCommandResult.NotSticky;
    }

    public override void OnTimeout(int startId)
    {
        WatchiousProcess.Session?.OnServiceTimeout();
    }

    public override void OnTimeout(int startId, [GeneratedEnum] ForegroundService fgsType)
    {
        WatchiousProcess.Session?.OnServiceTimeout();
    }

    public override IBinder? OnBind(Intent? intent)
    {
        return null;
    }
}
