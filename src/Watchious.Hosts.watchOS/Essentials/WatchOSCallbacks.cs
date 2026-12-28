using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Watchious.Essentials;

namespace Watchious.Hosts.watchOS.Essentials;

// The Swift host's callbacks for the watch APIs, registered once before the app starts. Native callbacks are static, so
// each reaches the service that registered itself here. The services guard the app's event handlers (WatchEvents); any
// other exception is logged here rather than thrown, because one that escapes into Swift ends the app.
internal static unsafe class WatchOSCallbacks
{
    private static readonly ConcurrentDictionary<long, TaskCompletionSource<int>> Pending = new();
    private static readonly ConcurrentDictionary<int, IWatchOSSensor> Sensors = new();
    private static long _lastToken;
    private static int _isRegistered;

    public static ILogger Logger { get; set; } = NullLogger.Instance;

    public static WatchOSAppLifecycle? AppLifecycle { get; set; }

    public static WatchOSAmbientMode? AmbientMode { get; set; }

    public static WatchOSAccessibilitySettings? AccessibilitySettings { get; set; }

    public static WatchOSBattery? Battery { get; set; }

    public static WatchOSThermalStatus? ThermalStatus { get; set; }

    public static WatchOSGeolocation? Geolocation { get; set; }

    public static void Register()
    {
        if (Interlocked.Exchange(ref _isRegistered, 1) == 1)
        {
            return;
        }

        WatchOSNative.EssentialsSetCallbacks(&OnCompleted, &OnAppState, &OnAmbient, &OnAmbientTick, &OnAccessibilitySettings, &OnDeviceState, &OnLocation, &OnLocationFailed, &OnSensor, &OnNotificationResponse, &OnNotificationView, &OnBackgroundRefresh, &OnTransferFinished, &OnSession);
    }

    public static long NextToken()
    {
        return Interlocked.Increment(ref _lastToken);
    }

    // Starts a native call that completes through OnCompleted with the token it is given.
    public static Task<int> RunAsync(Action<long> start)
    {
        var token = NextToken();
        var result = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        Pending[token] = result;
        start(token);
        return result.Task;
    }

    // Like RunAsync, but cancelling stops waiting for the native answer, which may never come, and asks the native
    // side to stop. Without await, which this unsafe class can't use.
    public static Task<int> RunAsync(Action<long> start, Action stop, CancellationToken cancellationToken)
    {
        var token = NextToken();
        var result = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        Pending[token] = result;
        start(token);
        var cancelling = cancellationToken.Register(() =>
        {
            stop();
            if (Pending.TryRemove(token, out var pending))
            {
                pending.TrySetCanceled(cancellationToken);
            }
        });
        result.Task.ContinueWith(_ => cancelling.Dispose(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        return result.Task;
    }

    public static void SetSensor(WatchOSSensorKind kind, IWatchOSSensor sensor)
    {
        Sensors[(int)kind] = sensor;
    }

    // Only while it is still the registered one: a newer sensor of the same kind may have taken its place.
    public static void RemoveSensor(WatchOSSensorKind kind, IWatchOSSensor sensor)
    {
        Sensors.TryRemove(new KeyValuePair<int, IWatchOSSensor>((int)kind, sensor));
    }

    [UnmanagedCallersOnly]
    private static void OnCompleted(long token, int result)
    {
        if (Pending.TryRemove(token, out var pending))
        {
            pending.TrySetResult(result);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnAppState(int state)
    {
        Raise(() => AppLifecycle?.OnNativeState(state));
        Raise(() => WatchOSSavedState.OnAppState((AppState)state));
        if (state == (int)AppState.Background)
        {
            Raise(() => WatchOSBackgroundRefresh.Request(TimeSpan.Zero));
        }
    }

    [UnmanagedCallersOnly]
    private static void OnAmbient(int isAmbient)
    {
        Raise(() => AmbientMode?.OnNativeAmbient(isAmbient != 0));
    }

    [UnmanagedCallersOnly]
    private static void OnAmbientTick()
    {
        Raise(() => AmbientMode?.OnNativeAmbientTick());
    }

    [UnmanagedCallersOnly]
    private static void OnAccessibilitySettings()
    {
        Raise(() => AccessibilitySettings?.OnNativeChanged());
    }

    [UnmanagedCallersOnly]
    private static void OnDeviceState(int state)
    {
        Raise(() =>
        {
            if ((WatchOSDeviceState)state == WatchOSDeviceState.LowPowerMode)
            {
                Battery?.OnNativeLowPowerMode();
            }
            else
            {
                ThermalStatus?.OnNativeChanged();
            }
        });
    }

    [UnmanagedCallersOnly]
    private static void OnLocation(long token, double* values)
    {
        var location = WatchOSGeolocation.ToLocation(new ReadOnlySpan<double>(values, 8));
        Raise(() => Geolocation?.OnNativeLocation(token, location));
    }

    [UnmanagedCallersOnly]
    private static void OnLocationFailed(long token, int code)
    {
        Raise(() => Geolocation?.OnNativeFailed(token, code));
    }

    [UnmanagedCallersOnly]
    private static void OnSensor(int kind, double* values, int count)
    {
        if (Sensors.TryGetValue(kind, out var sensor))
        {
            var numbers = new ReadOnlySpan<double>(values, count).ToArray();
            Raise(() => sensor.OnNativeReading(numbers));
        }
    }

    // On a thread pool thread, as the app's handlers may take their time.
    [UnmanagedCallersOnly]
    private static void OnNotificationResponse(long token, byte* jsonUtf8)
    {
        var json = Marshal.PtrToStringUTF8((nint)jsonUtf8) ?? "";
        Task.Run(() => WatchOSNotificationCenter.HandleResponseAsync(token, json));
    }

    [UnmanagedCallersOnly]
    private static void OnNotificationView(long id, byte* jsonUtf8)
    {
        var json = Marshal.PtrToStringUTF8((nint)jsonUtf8);
        Raise(() => WatchOSNotificationCenter.ShowView(id, json));
    }

    [UnmanagedCallersOnly]
    private static void OnBackgroundRefresh(long token)
    {
        if (token == 0)
        {
            Raise(WatchOSBackgroundRefresh.Cancel);
            return;
        }

        Task.Run(() => WatchOSBackgroundRefresh.RunAsync(token));
    }

    [UnmanagedCallersOnly]
    private static void OnTransferFinished(long token, byte* jsonUtf8)
    {
        if (token == 0)
        {
            Raise(WatchOSTransferResults.Cancel);
            return;
        }

        var json = Marshal.PtrToStringUTF8((nint)jsonUtf8)!;
        Task.Run(() => WatchOSTransferResults.HandleAsync(token, json));
    }

    // On a thread pool thread, as the app's handler of an alarm may take its time.
    [UnmanagedCallersOnly]
    private static void OnSession(int sessionEvent, int reason)
    {
        Task.Run(() => WatchOSRuntimeSession.OnNativeEventAsync(sessionEvent, reason));
    }

    private static void Raise(Action raise)
    {
        try
        {
            raise();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "A callback of a watch API threw.");
        }
    }
}
