using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace Watchious.ActivityRecognition;

// Core Motion's CMMotionActivityManager through the SwiftUI host (watchOS/ActivityRecognition.swift).
internal sealed partial class CoreMotionActivities : IActivityBackend
{
    // The registered instance, which the native callback (static by nature) reaches. The service is a singleton.
    private static CoreMotionActivities? _current;

    private readonly ILogger _logger;
    private volatile Action<RecognizedActivity>? _received;

    public CoreMotionActivities(ILogger logger)
    {
        _logger = logger;
        _current = this;
    }

    public bool IsSupported => ReadIsSupported() != 0;

    public unsafe Task StartAsync(Action<RecognizedActivity> received)
    {
        _received = received;
        Start(&OnActivity);
        return Task.CompletedTask;
    }

    public void Stop()
    {
        _received = null;
        StopUpdates();
    }

    // The native callback must not let exceptions escape into Swift.
    [UnmanagedCallersOnly]
    private static void OnActivity(int activities, int confidence, double secondsSince1970)
    {
        try
        {
            _current?._received?.Invoke(PlatformActivities.FromApple(activities, confidence, secondsSince1970));
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A Core Motion callback threw.");
        }
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_activity_is_supported")]
    private static partial int ReadIsSupported();

    [LibraryImport("__Internal", EntryPoint = "watchious_activity_start")]
    private static unsafe partial void Start(delegate* unmanaged<int, int, double, void> onActivity);

    [LibraryImport("__Internal", EntryPoint = "watchious_activity_stop")]
    private static partial void StopUpdates();
}
