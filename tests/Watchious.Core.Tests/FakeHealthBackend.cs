using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Watchious.Essentials;
using Watchious.Health;

namespace Watchious.Core.Tests;

internal sealed class MemoryWorkoutStore : IWorkoutStore
{
    public SavedWorkout? Saved { get; set; }

    public SavedWorkout? Load()
    {
        return Saved;
    }

    public void Save(SavedWorkout workout)
    {
        Saved = workout;
    }

    public void Clear()
    {
        Saved = null;
    }
}

internal sealed class FakeHealthBackend : IHealthBackend
{
    public List<string> Calls { get; } = [];

    public HealthPermissionStatus PermissionStatus { get; init; } = HealthPermissionStatus.Granted;

    public PermissionAnswer PermissionAnswer { get; init; }

    public Exception? PermissionError { get; init; }

    public bool IsBackgroundReadDeclared { get; init; } = true;

    public Func<bool>? OpensPermissionSettings { get; init; }

    public string? StartedWorkoutId { get; private set; }

    public WorkoutOptions? StartOptions { get; private set; }

    public Exception? StartError { get; init; }

    public bool IsStillRunning { get; init; }

    public TaskCompletionSource<bool>? Recovery { get; init; }

    public TaskCompletionSource Detached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public List<HealthPermissionDto> RequestedPermissions { get; } = [];

    public bool IsSupported => true;

    public bool KeepsWorkouts => true;

    public string PlatformName => "Wear OS";

    public IReadOnlyCollection<HealthDataType> SupportedDataTypes => Records is null ? HealthDataTypes.All : HealthDataTypes.WithRecords;

    public HealthDataSdk DataSdk => HealthDataSdk.GoogleHealthServices;

    public string? DataOrigin => "com.kebechet.watch";

    public FakeHeartRateBackend HeartRate { get; } = new();

    IHeartRateBackend IHealthBackend.HeartRate => HeartRate;

    public FakeDailyTotalsBackend Today { get; } = new();

    IDailyTotalsBackend IHealthBackend.Today => Today;

    public IHealthRecordsBackend? Records { get; set; }

    public IAppleWorkoutBackend? AppleWorkouts { get; set; }

    public Action<double, DateTimeOffset>? HeartRateReceived { get; set; }

    public Action<IReadOnlyDictionary<WorkoutMetric, double>>? MetricsReceived { get; set; }

    public Action<IReadOnlyList<Location>>? LocationsReceived { get; set; }

    public Action<WorkoutSessionState, DateTimeOffset>? WorkoutStateChanged { get; set; }

    public Action<WorkoutEndReason, DateTimeOffset>? WorkoutEnded { get; set; }

    public Exception? EndError { get; init; }

    // As on a watch, which says that the workout is paused or runs again; without it Pause and Resume wait.
    public bool ReportsStates { get; init; } = true;

    // Runs while the watch starts, ends or recovers the workout.
    public Action<FakeHealthBackend>? Meanwhile { get; init; }

    public bool IsMeanwhileActive { get; set; } = true;

    public bool IsOtherAppsWorkoutRunning { get; init; }

    public void EndFromThePlatform(WorkoutEndReason reason = WorkoutEndReason.OtherApp, DateTimeOffset? time = null)
    {
        WorkoutEnded?.Invoke(reason, time ?? DateTimeOffset.UtcNow);
    }

    public void ReportState(WorkoutSessionState state, DateTimeOffset? time = null)
    {
        WorkoutStateChanged?.Invoke(state, time ?? DateTimeOffset.UtcNow);
    }

    public void SendMetrics(params (WorkoutMetric Metric, double Value)[] values)
    {
        MetricsReceived?.Invoke(values.ToDictionary(value => value.Metric, value => value.Value));
    }

    public void SendLocations(params Location[] locations)
    {
        LocationsReceived?.Invoke(locations);
    }

    public void SendHeartRate(double beatsPerMinute, DateTimeOffset? time = null)
    {
        HeartRateReceived?.Invoke(beatsPerMinute, time ?? DateTimeOffset.UtcNow);
    }

    public HealthPermissionStatus GetPermissionStatus(HealthPermissionDto permission)
    {
        return PermissionStatus;
    }

    public Task<PermissionAnswer> RequestPermissionsAsync(
        IReadOnlyList<HealthPermissionDto> permissions,
        bool canRequestBackgroundRead,
        CancellationToken cancellationToken)
    {
        RequestedPermissions.AddRange(permissions);
        cancellationToken.ThrowIfCancellationRequested();
        return PermissionError is null ? Task.FromResult(PermissionAnswer) : Task.FromException<PermissionAnswer>(PermissionError);
    }

    public void EnsureBackgroundReadDeclared()
    {
        if (!IsBackgroundReadDeclared)
        {
            throw new InvalidOperationException("WatchiousHealthInBackground");
        }
    }

    public bool OpenPermissionSettings()
    {
        return OpensPermissionSettings?.Invoke() ?? false;
    }

    public Task<bool> RequestRoutePermissionAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(true);
    }

    public Task<WorkoutCapabilities> GetCapabilitiesAsync()
    {
        return Task.FromResult(HealthKitActivityTypes.Capabilities);
    }

    public Task StartWorkoutAsync(string workoutId, ActivityType activityType, WorkoutOptions options)
    {
        StartedWorkoutId = workoutId;
        StartOptions = options;
        Calls.Add($"start {activityType}{(options.ReplaceOtherAppsWorkout ? " instead" : "")}");
        RunMeanwhile();
        if (IsOtherAppsWorkoutRunning && !options.ReplaceOtherAppsWorkout)
        {
            return Task.FromException(new WorkoutStartException(WorkoutStartError.OtherAppsWorkoutRunning, "Another app's workout is running."));
        }

        return StartError is null ? Task.CompletedTask : Task.FromException(StartError);
    }

    public LapSummary? LapSummary { get; set; }

    // The watch's answer to a lap, for a test in which it takes a while.
    public Task<LapSummary?>? LapAnswer { get; set; }

    public Task<LapSummary?> MarkLapAsync()
    {
        Calls.Add("lap");
        return LapAnswer ?? Task.FromResult(LapSummary);
    }

    public Task PauseWorkoutAsync()
    {
        Calls.Add("pause");
        if (ReportsStates)
        {
            ReportState(WorkoutSessionState.Paused);
        }

        return Task.CompletedTask;
    }

    public Task ResumeWorkoutAsync()
    {
        Calls.Add("resume");
        if (ReportsStates)
        {
            ReportState(WorkoutSessionState.Running);
        }

        return Task.CompletedTask;
    }

    public Task EndWorkoutAsync()
    {
        Calls.Add("end");
        RunMeanwhile();
        return EndError is null ? Task.CompletedTask : Task.FromException(EndError);
    }

    public Task<bool> RecoverWorkoutAsync(WorkoutOptions options)
    {
        Calls.Add($"recover{(options.RecordRoute ? " with route" : "")}{(options.SaveInHealth ? "" : " to discard")}{(options.MirrorToPhone ? " with the phone" : "")}");
        RunMeanwhile();
        return Recovery is null ? Task.FromResult(IsStillRunning) : Recovery.Task;
    }

    public List<byte[]> SentToPhone { get; } = [];

    public void SendToPhone(byte[] data)
    {
        SentToPhone.Add(data);
    }

    public void Detach()
    {
        Calls.Add("detach");
        Detached.TrySetResult();
    }

    private void RunMeanwhile()
    {
        if (IsMeanwhileActive)
        {
            Meanwhile?.Invoke(this);
        }
    }
}
