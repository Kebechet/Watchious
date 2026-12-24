using System.Text.Json;
using Foundation;
using HealthKit;

namespace Watchious.Samples.Phone.Platforms.iOS;

// The workout that runs on the Apple Watch, live on the iPhone: WorkoutOptions.MirrorToPhone on the watch. The watch saves it, and
// it comes to the iPhone's Health app by itself. Kebechet.Maui.Health is to replace this:
// https://github.com/Kebechet/Maui.Health/issues/72
public sealed class MirroredWorkout : HKWorkoutSessionDelegate
{
    private readonly HKHealthStore _store = new();
    private HKWorkoutSession? _session;

    public static MirroredWorkout Shared { get; } = new();

    // Raised on any thread.
    public event EventHandler<string>? Changed;

    public bool IsRunning => _session is not null;

    // Early in the app's start: iOS starts the app in the background for a workout, and HealthKit gives the session only to this
    // handler. It gives a new session after the watch was out of reach.
    public void Listen()
    {
        if (HKHealthStore.IsHealthDataAvailable)
        {
            _store.WorkoutSessionMirroringStartHandler = OnStarted;
        }
    }

    // Without this the watch can't mirror its workout.
    public async Task<string> AllowAsync()
    {
        var workout = new NSSet(HKObjectType.WorkoutType);
        var (_, error) = await _store.RequestAuthorizationToShareAsync(workout, workout);
        return error is null ? "Asked for the workouts" : error.LocalizedDescription;
    }

    public void PauseOrResume()
    {
        if (_session?.State == HKWorkoutSessionState.Running)
        {
            _session.Pause();
        }
        else
        {
            _session?.Resume();
        }
    }

    // The watch then ends its session and saves the workout.
    public void End()
    {
        _session?.StopActivity(NSDate.Now);
    }

    private void OnStarted(HKWorkoutSession session)
    {
        _session = session;
        session.Delegate = this;
        Changed?.Invoke(this, $"{session.WorkoutConfiguration.ActivityType} started on the watch");
    }

    public override void DidChangeToState(HKWorkoutSession workoutSession, HKWorkoutSessionState toState, HKWorkoutSessionState fromState, NSDate date)
    {
        if (toState == HKWorkoutSessionState.Ended)
        {
            _session = null;
        }

        Changed?.Invoke(this, $"Watch workout: {toState}");
    }

    public override void DidFail(HKWorkoutSession workoutSession, NSError error)
    {
        Changed?.Invoke(this, $"Watch workout failed: {error.LocalizedDescription}");
    }

    // More than one when iOS had suspended the app.
    public override void DidReceiveData(HKWorkoutSession workoutSession, NSData[] data)
    {
        var metrics = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(data[^1].AsStream())!;
        Changed?.Invoke(this, $"Watch workout: {string.Join(", ", metrics.Where(metric => metric.Key != "workoutId").Select(metric => $"{metric.Key} {metric.Value}"))}");
    }

    public override void DidDisconnect(HKWorkoutSession workoutSession, NSError? error)
    {
        _session = null;
        Changed?.Invoke(this, $"Watch workout: no longer connected {error?.LocalizedDescription}");
    }
}
