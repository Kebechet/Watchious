using Kebechet.Types.Health.Models.Metrics;

namespace Watchious.Health;

// What Kebechet.Types.Health has no types for yet: https://github.com/Kebechet/Watchious/issues/@ISSUE@

/// <summary>The heart rate while the user rests, which an Apple Watch works out for each day.</summary>
public class RestingHeartRateDto : HealthMetricBase
{
    /// <summary>In beats per minute.</summary>
    public required double BeatsPerMinute { get; init; }

    /// <summary>"BPM".</summary>
    public required string Unit { get; init; }
}

/// <summary>How much the time between two heartbeats varies, as SDNN: the standard deviation, which HealthKit has.</summary>
/// <remarks>Not the RMSSD of Android's Health Connect, whose values can't be compared with these.</remarks>
public class HeartRateVariabilityDto : HealthMetricBase
{
    /// <summary>The standard deviation in milliseconds.</summary>
    public required double Milliseconds { get; init; }
}

/// <summary>How much oxygen the blood carries.</summary>
public class OxygenSaturationDto : HealthMetricBase
{
    /// <summary>From 0 to 100.</summary>
    public required double Percentage { get; init; }

    /// <summary>"%".</summary>
    public required string Unit { get; init; }
}

/// <summary>Water that the user drank.</summary>
public class HydrationDto : HealthMetricBase, IHealthTimeRange
{
    /// <summary>In liters.</summary>
    public required double Volume { get; init; }

    /// <summary>"L".</summary>
    public required string Unit { get; init; }

    /// <summary>When the user began to drink.</summary>
    public required DateTimeOffset StartTime { get; init; }

    /// <summary>When the user stopped drinking.</summary>
    public required DateTimeOffset EndTime { get; init; }
}

/// <summary>A part of the night in one stage of sleep.</summary>
/// <remarks>⚠️ They overlap: <see cref="SleepStage.InBed"/> covers the others, and two apps may have recorded the same night.</remarks>
public class SleepDto : HealthMetricBase, IHealthTimeRange
{
    /// <summary>How the user slept.</summary>
    public required SleepStage Stage { get; init; }

    /// <summary>When the stage began.</summary>
    public required DateTimeOffset StartTime { get; init; }

    /// <summary>When the stage ended.</summary>
    public required DateTimeOffset EndTime { get; init; }
}

/// <summary>A stage of sleep, as HealthKit has them.</summary>
public enum SleepStage
{
    /// <summary>In bed, awake or asleep.</summary>
    InBed = 0,

    /// <summary>Asleep, by a device or an app that doesn't tell the stage.</summary>
    Asleep = 1,

    /// <summary>Awake in between.</summary>
    Awake = 2,

    /// <summary>Light sleep, which Apple calls core sleep.</summary>
    Core = 3,

    /// <summary>Deep sleep.</summary>
    Deep = 4,

    /// <summary>REM sleep.</summary>
    Rem = 5,
}

/// <summary>Time that the user spent mindfully, such as with a breathing exercise.</summary>
public class MindfulSessionDto : HealthMetricBase, IHealthTimeRange
{
    /// <summary>When it began.</summary>
    public required DateTimeOffset StartTime { get; init; }

    /// <summary>When it ended.</summary>
    public required DateTimeOffset EndTime { get; init; }
}

/// <summary>What the user did on one day, as the rings of Apple's Activity app show it.</summary>
public class ActivityRingsDto : HealthMetricBase
{
    /// <summary>The day.</summary>
    public required DateOnly Day { get; init; }

    /// <summary>The Move ring: kilocalories burned by moving. Null for a user whose ring counts <see cref="MoveMinutes"/>.</summary>
    public double? EnergyBurned { get; init; }

    /// <summary>The goal of the Move ring in kilocalories. Null for a user whose ring counts <see cref="MoveMinutes"/>.</summary>
    public double? EnergyBurnedGoal { get; init; }

    /// <summary>The Move ring of a user, usually a child, whose ring counts minutes. Null for the others.</summary>
    public double? MoveMinutes { get; init; }

    /// <summary>The goal of the Move ring in minutes, for a user whose ring counts them.</summary>
    public double? MoveMinutesGoal { get; init; }

    /// <summary>The Exercise ring, in minutes.</summary>
    public required double ExerciseMinutes { get; init; }

    /// <summary>The goal of the Exercise ring. Null when the user has none.</summary>
    public double? ExerciseMinutesGoal { get; init; }

    /// <summary>The Stand ring: the hours in which the user stood.</summary>
    public required int StandHours { get; init; }

    /// <summary>The goal of the Stand ring. Null when the user has none.</summary>
    public int? StandHoursGoal { get; init; }

    /// <summary>Whether the user paused their rings on that day.</summary>
    public bool IsPaused { get; init; }
}
