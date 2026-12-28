using Kebechet.Types.Health.Enums;
using Watchious.Essentials;

namespace Watchious.Health;

/// <summary>What only an Apple Watch has for workouts: several sports in one, such as a triathlon, and the heart rate zones.</summary>
/// <remarks>
/// IHealthService.Activity starts, pauses and ends the workout as any other. How hard it was is saved with a
/// <see cref="WorkoutEffortWriteData"/>.
/// </remarks>
public interface IAppleWorkoutService
{
    /// <summary>Whether this is an Apple Watch. On any other all else here throws a FeatureNotSupportedException.</summary>
    bool IsSupported { get; }

    /// <summary>
    /// Begins the next sport of the running workout, which was started with ActivityType.SwimBikeRun. The one before ends with it.
    /// </summary>
    /// <remarks>ActivityType.Transition is for the time between two sports.</remarks>
    /// <param name="activityType">What the user does now.</param>
    /// <param name="swim">Where a swim takes place, which ActivityType.Swimming needs.</param>
    /// <returns>A task that completes when the watch measures the new sport.</returns>
    /// <exception cref="ArgumentException">A swim came without its place.</exception>
    /// <exception cref="InvalidOperationException">No workout runs, or the watch refuses the sport in it.</exception>
    /// <exception cref="TimeoutException">The watch didn't answer in 10 seconds.</exception>
    /// <exception cref="FeatureNotSupportedException">The app runs on Wear OS.</exception>
    Task BeginActivity(ActivityType activityType, Swim? swim = null);

    /// <summary>The running workout's sports and heart rate zones so far.</summary>
    /// <returns>The details, or null when none runs.</returns>
    /// <exception cref="FeatureNotSupportedException">The app runs on Wear OS.</exception>
    Task<AppleWorkoutDetails?> GetDetails();

    /// <summary>The sports, the heart rate zones and the effort of a workout of this app that has ended or runs.</summary>
    /// <param name="workoutId">The Id of its WorkoutDto.</param>
    /// <returns>The details, or null when the watch has no such workout: any more, or because of WorkoutOptions.SaveInHealth.</returns>
    /// <exception cref="PermissionException">The user wasn't asked for workouts (IHealthService.RequestPermissions).</exception>
    /// <exception cref="FeatureNotSupportedException">The app runs on Wear OS.</exception>
    Task<AppleWorkoutDetails?> GetDetails(string workoutId);

    /// <summary>The user's heart rate zones, for a page without a workout. Health works them out, or the user sets them in its settings.</summary>
    /// <returns>The zones, the lowest first, without any time in them.</returns>
    /// <exception cref="FeatureNotSupportedException">The app runs on Wear OS.</exception>
    Task<IReadOnlyList<HeartRateZone>> GetHeartRateZones();

    /// <summary>The heart rate of the running workout has come into another zone, which this has. Raised on any thread.</summary>
    /// <remarks>Never on Wear OS. Subscribers unsubscribe when they are disposed.</remarks>
    event EventHandler<HeartRateZone>? HeartRateZoneChanged;
}

/// <summary>What an Apple Watch knows about a workout beyond its WorkoutDto.</summary>
public sealed record AppleWorkoutDetails
{
    /// <summary>The sports of a workout with several, the first one first. Any other workout has just its own.</summary>
    public required IReadOnlyList<WorkoutActivity> Activities { get; init; }

    /// <summary>How long the heart rate was in each zone, the lowest first. Empty without any heart rate.</summary>
    public required IReadOnlyList<HeartRateZone> HeartRateZones { get; init; }

    /// <summary>
    /// How hard the user found the workout, from 1 to 10. Null when neither they nor the app said it, or when the app may not read what
    /// they said elsewhere.
    /// </summary>
    public int? EffortScore { get; init; }

    /// <summary>Probe.</summary>
    public string? Probe { get; init; }
}

/// <summary>One sport of a workout.</summary>
public sealed record WorkoutActivity
{
    /// <summary>The sport.</summary>
    public required ActivityType ActivityType { get; init; }

    /// <summary>When it began.</summary>
    public required DateTimeOffset StartTime { get; init; }

    /// <summary>When it ended. Null for the one that the user does now.</summary>
    public DateTimeOffset? EndTime { get; init; }

    /// <summary>How long it took, without the pauses.</summary>
    public required TimeSpan ActiveDuration { get; init; }

    /// <summary>How far the user came in it, in meters. Null when the watch doesn't measure it.</summary>
    public double? Distance { get; init; }

    /// <summary>The energy that the user burned in it, in kilocalories. Null when the watch doesn't measure it.</summary>
    public double? EnergyBurned { get; init; }

    /// <summary>In beats per minute. Null without any heart rate in it.</summary>
    public double? AverageHeartRate { get; init; }

    /// <summary>In beats per minute. Null without any heart rate in it.</summary>
    public double? MaxHeartRate { get; init; }

    /// <summary>In beats per minute. Null without any heart rate in it.</summary>
    public double? MinHeartRate { get; init; }
}

/// <summary>A range of heart rates that stands for how hard the user trains.</summary>
public sealed record HeartRateZone
{
    /// <summary>1 for the lowest one.</summary>
    public required int Number { get; init; }

    /// <summary>In beats per minute. Null for the lowest one.</summary>
    public double? Minimum { get; init; }

    /// <summary>In beats per minute. Null for the highest one.</summary>
    public double? Maximum { get; init; }

    /// <summary>How long the heart rate was in it during the workout.</summary>
    public TimeSpan Duration { get; init; }
}
