using Kebechet.Types.Health.Enums;
using Watchious.Essentials;

namespace Watchious.Health;

// What only HealthKit does with workouts. Every call throws InvalidOperationException when the watch fails.
internal interface IAppleWorkoutBackend
{
    // Completes when the sport has begun.
    Task BeginActivityAsync(ActivityType activityType, Swim? swim);

    // The running workout's without an id. Null when there is none.
    Task<AppleWorkoutDetails?> GetDetailsAsync(string? workoutId);

    Task<IReadOnlyList<HeartRateZone>> GetHeartRateZonesAsync();

    // The zone that the heart rate is in now, at each change.
    Action<HeartRateZone>? HeartRateZoneChanged { get; set; }
}

internal sealed class AppleWorkoutService : IAppleWorkoutService, IDisposable
{
    // As HealthService waits for the watch.
    private static readonly TimeSpan BeginTime = TimeSpan.FromSeconds(10);

    private readonly IHealthService _health;
    private readonly IHealthBackend _backend;
    private readonly WatchEvents _events;
    private readonly TimeProvider _timeProvider;

    public AppleWorkoutService(IHealthService health, IHealthBackend backend, WatchEvents events, TimeProvider? timeProvider = null)
    {
        _health = health;
        _backend = backend;
        _events = events;
        _timeProvider = timeProvider ?? TimeProvider.System;
        if (_backend.AppleWorkouts is not null)
        {
            _backend.AppleWorkouts.HeartRateZoneChanged = OnHeartRateZoneChanged;
        }
    }

    public event EventHandler<HeartRateZone>? HeartRateZoneChanged;

    public bool IsSupported => _backend.AppleWorkouts is not null;

    private IAppleWorkoutBackend Workouts => _backend.AppleWorkouts ?? throw new FeatureNotSupportedException(
        $"Only an Apple Watch has workouts with several sports and heart rate zones, not a watch with {_backend.PlatformName}.");

    public async Task BeginActivity(ActivityType activityType, Swim? swim = null)
    {
        var workouts = Workouts;
        Swim.EnsureGiven(activityType, swim, nameof(swim));
        var workout = await _health.Activity.GetActive();
        if (workout is null)
        {
            throw new InvalidOperationException("No workout runs.");
        }

        try
        {
            await workouts.BeginActivityAsync(activityType, swim).WaitAsync(BeginTime, _timeProvider);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException($"The watch hasn't begun {activityType} yet.", exception);
        }
    }

    public async Task<AppleWorkoutDetails?> GetDetails()
    {
        var workouts = Workouts;
        var workout = await _health.Activity.GetActive();
        return workout is null ? null : await workouts.GetDetailsAsync(null);
    }

    public async Task<AppleWorkoutDetails?> GetDetails(string workoutId)
    {
        ArgumentException.ThrowIfNullOrEmpty(workoutId);
        var workouts = Workouts;
        var running = await _health.Activity.GetActive();
        return await workouts.GetDetailsAsync(workoutId == running?.Id ? null : workoutId);
    }

    public Task<IReadOnlyList<HeartRateZone>> GetHeartRateZones()
    {
        return Workouts.GetHeartRateZonesAsync();
    }

    public void Dispose()
    {
        if (_backend.AppleWorkouts is not null)
        {
            _backend.AppleWorkouts.HeartRateZoneChanged = null;
        }
    }

    private void OnHeartRateZoneChanged(HeartRateZone zone)
    {
        _events.Raise(HeartRateZoneChanged, this, zone);
    }
}
