using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

/// <summary>A workout that the user does later in an Apple Watch's own Workout app, with IAppleWorkoutPlanService.</summary>
/// <remarks>One of CustomWorkoutPlan, SingleGoalWorkoutPlan, PacerWorkoutPlan and SwimBikeRunWorkoutPlan.</remarks>
public abstract record WorkoutPlan
{
    private protected WorkoutPlan()
    {
    }

    /// <summary>Tells one plan from another. The app can keep it to find the plan again among the scheduled ones.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();
}

/// <summary>Steps one after another, such as intervals with a warm-up and a cool-down.</summary>
/// <remarks>
/// <code>
/// new CustomWorkoutPlan
/// {
///     ActivityType = ActivityType.Running,
///     Name = "6 × 400 m",
///     WarmUp = new() { Goal = WorkoutGoal.Time(TimeSpan.FromMinutes(10)) },
///     Blocks =
///     [
///         new()
///         {
///             Repeat = 6,
///             Steps =
///             [
///                 new() { Goal = WorkoutGoal.Distance(400) },
///                 new() { Goal = WorkoutGoal.Time(TimeSpan.FromSeconds(90)), IsRecovery = true },
///             ],
///         },
///     ],
///     CoolDown = new(),
/// }
/// </code>
/// </remarks>
public sealed record CustomWorkoutPlan : WorkoutPlan
{
    /// <summary>What the user does.</summary>
    public required ActivityType ActivityType { get; init; }

    /// <summary>Inside or outdoors. Null leaves it open.</summary>
    public WorkoutPlace? Place { get; init; }

    /// <summary>What the Workout app calls it.</summary>
    public string? Name { get; init; }

    /// <summary>The step before the blocks.</summary>
    public WorkoutStep? WarmUp { get; init; }

    /// <summary>The steps between the warm-up and the cool-down.</summary>
    public IReadOnlyList<WorkoutBlock> Blocks { get; init; } = [];

    /// <summary>The step after the blocks.</summary>
    public WorkoutStep? CoolDown { get; init; }
}

/// <summary>A workout until a distance, an energy or a time is reached.</summary>
public sealed record SingleGoalWorkoutPlan : WorkoutPlan
{
    /// <summary>What the user does.</summary>
    public required ActivityType ActivityType { get; init; }

    /// <summary>Inside or outdoors. Null leaves it open.</summary>
    public WorkoutPlace? Place { get; init; }

    /// <summary>For ActivityType.Swimming: where. The Workout app knows the length of the user's pool.</summary>
    public SwimPlace? SwimPlace { get; init; }

    /// <summary>What to reach. Null for a workout that the user ends.</summary>
    public WorkoutGoal? Goal { get; init; }
}

/// <summary>A distance in a certain time. The Workout app shows whether the user is ahead or behind.</summary>
public sealed record PacerWorkoutPlan : WorkoutPlan
{
    /// <summary>What the user does.</summary>
    public required ActivityType ActivityType { get; init; }

    /// <summary>Inside or outdoors. Null leaves it open.</summary>
    public WorkoutPlace? Place { get; init; }

    /// <summary>How far, in meters.</summary>
    public required double Distance { get; init; }

    /// <summary>In which time.</summary>
    public required TimeSpan Time { get; init; }
}

/// <summary>Swimming, cycling and running in one workout.</summary>
public sealed record SwimBikeRunWorkoutPlan : WorkoutPlan
{
    /// <summary>What the Workout app calls it.</summary>
    public string? Name { get; init; }

    /// <summary>The sports in their order.</summary>
    public required IReadOnlyList<WorkoutPlanSport> Sports { get; init; }
}

/// <summary>One sport of a SwimBikeRunWorkoutPlan.</summary>
public sealed record WorkoutPlanSport
{
    /// <summary>ActivityType.Swimming, Cycling or Running.</summary>
    public required ActivityType ActivityType { get; init; }

    /// <summary>For cycling and running: inside or outdoors. Null leaves it open.</summary>
    public WorkoutPlace? Place { get; init; }

    /// <summary>For swimming: where.</summary>
    public SwimPlace? SwimPlace { get; init; }
}

/// <summary>Where a planned swim takes place.</summary>
public enum SwimPlace
{
    /// <summary>In a pool.</summary>
    Pool,

    /// <summary>In a lake, a river or the sea.</summary>
    OpenWater,
}

/// <summary>Steps of a CustomWorkoutPlan that repeat together.</summary>
public sealed record WorkoutBlock
{
    /// <summary>The steps in their order.</summary>
    public required IReadOnlyList<IntervalStep> Steps { get; init; }

    /// <summary>How often the steps are done.</summary>
    public int Repeat { get; init; } = 1;
}

/// <summary>A part of a CustomWorkoutPlan.</summary>
public record WorkoutStep
{
    /// <summary>What ends the step. Null when the user does.</summary>
    public WorkoutGoal? Goal { get; init; }

    /// <summary>What the watch tells the user during the step.</summary>
    public WorkoutAlert? Alert { get; init; }

    /// <summary>What the Workout app calls the step.</summary>
    public string? Name { get; init; }
}

/// <summary>A step of a WorkoutBlock.</summary>
public sealed record IntervalStep : WorkoutStep
{
    /// <summary>Whether the user recovers in it. Otherwise it is work.</summary>
    public bool IsRecovery { get; init; }
}

/// <summary>What a WorkoutAlert watches.</summary>
// The names are what WorkoutPlans.swift reads.
public enum WorkoutAlertKind
{
    /// <summary>The heart rate in beats per minute.</summary>
    HeartRate,

    /// <summary>One of the user's heart rate zones.</summary>
    HeartRateZone,

    /// <summary>The steps or the turns of the pedals per minute.</summary>
    Cadence,

    /// <summary>The power in watts.</summary>
    Power,

    /// <summary>One of the user's power zones.</summary>
    PowerZone,

    /// <summary>The speed in meters per second.</summary>
    Speed,
}

/// <summary>The watch tells the user when a value leaves what the step asks for.</summary>
/// <remarks>
/// <code>
/// Alert = WorkoutAlert.Pace(slowest: TimeSpan.FromMinutes(4.5), fastest: TimeSpan.FromMinutes(4))
/// </code>
/// </remarks>
public sealed record WorkoutAlert
{
    internal WorkoutAlert(WorkoutAlertKind kind, double minimum, double maximum, bool isAverage = false)
    {
        if (!double.IsFinite(minimum) || !double.IsFinite(maximum) || minimum < 0 || maximum <= 0 || maximum < minimum)
        {
            throw new ArgumentOutOfRangeException(nameof(minimum), $"{minimum} to {maximum}", "An alert goes from a value to the same or a higher one, above 0.");
        }

        Kind = kind;
        Minimum = minimum;
        Maximum = maximum;
        IsAverage = isAverage;
    }

    /// <summary>What it watches.</summary>
    public WorkoutAlertKind Kind { get; }

    /// <summary>The lowest value that is right, or the number of the zone.</summary>
    public double Minimum { get; }

    /// <summary>The highest value that is right. The same as Minimum for a single target and for a zone.</summary>
    public double Maximum { get; }

    /// <summary>Whether it is about the average of the step, for a power or a speed. Otherwise about the value of the moment.</summary>
    public bool IsAverage { get; }

    /// <summary>A heart rate between two values.</summary>
    /// <param name="minimum">In beats per minute.</param>
    /// <param name="maximum">In beats per minute.</param>
    /// <returns>The alert.</returns>
    public static WorkoutAlert HeartRate(double minimum, double maximum)
    {
        return new WorkoutAlert(WorkoutAlertKind.HeartRate, minimum, maximum);
    }

    /// <summary>One of the user's heart rate zones (IAppleWorkoutService.GetHeartRateZones).</summary>
    /// <param name="number">1 for the lowest.</param>
    /// <returns>The alert.</returns>
    public static WorkoutAlert HeartRateZone(int number)
    {
        return new WorkoutAlert(WorkoutAlertKind.HeartRateZone, number, number);
    }

    /// <summary>A cadence.</summary>
    /// <param name="target">In steps or turns per minute.</param>
    /// <returns>The alert.</returns>
    public static WorkoutAlert Cadence(double target)
    {
        return new WorkoutAlert(WorkoutAlertKind.Cadence, target, target);
    }

    /// <summary>A cadence between two values.</summary>
    /// <param name="minimum">In steps or turns per minute.</param>
    /// <param name="maximum">In steps or turns per minute.</param>
    /// <returns>The alert.</returns>
    public static WorkoutAlert Cadence(double minimum, double maximum)
    {
        return new WorkoutAlert(WorkoutAlertKind.Cadence, minimum, maximum);
    }

    /// <summary>A power.</summary>
    /// <param name="target">In watts.</param>
    /// <param name="isAverage">Whether it is about the average of the step.</param>
    /// <returns>The alert.</returns>
    public static WorkoutAlert Power(double target, bool isAverage = false)
    {
        return new WorkoutAlert(WorkoutAlertKind.Power, target, target, isAverage);
    }

    /// <summary>A power between two values.</summary>
    /// <param name="minimum">In watts.</param>
    /// <param name="maximum">In watts.</param>
    /// <param name="isAverage">Whether it is about the average of the step.</param>
    /// <returns>The alert.</returns>
    public static WorkoutAlert Power(double minimum, double maximum, bool isAverage = false)
    {
        return new WorkoutAlert(WorkoutAlertKind.Power, minimum, maximum, isAverage);
    }

    /// <summary>One of the power zones that the user has set for cycling.</summary>
    /// <param name="number">1 for the lowest.</param>
    /// <returns>The alert.</returns>
    public static WorkoutAlert PowerZone(int number)
    {
        return new WorkoutAlert(WorkoutAlertKind.PowerZone, number, number);
    }

    /// <summary>A speed.</summary>
    /// <param name="target">In meters per second.</param>
    /// <param name="isAverage">Whether it is about the average of the step.</param>
    /// <returns>The alert.</returns>
    public static WorkoutAlert Speed(double target, bool isAverage = false)
    {
        return new WorkoutAlert(WorkoutAlertKind.Speed, target, target, isAverage);
    }

    /// <summary>A speed between two values.</summary>
    /// <param name="minimum">In meters per second.</param>
    /// <param name="maximum">In meters per second.</param>
    /// <param name="isAverage">Whether it is about the average of the step.</param>
    /// <returns>The alert.</returns>
    public static WorkoutAlert Speed(double minimum, double maximum, bool isAverage = false)
    {
        return new WorkoutAlert(WorkoutAlertKind.Speed, minimum, maximum, isAverage);
    }

    /// <summary>A speed as a pace.</summary>
    /// <param name="target">The time for a kilometer.</param>
    /// <param name="isAverage">Whether it is about the average of the step.</param>
    /// <returns>The alert.</returns>
    public static WorkoutAlert Pace(TimeSpan target, bool isAverage = false)
    {
        return Speed(ToSpeed(target), isAverage);
    }

    /// <summary>A speed between two paces.</summary>
    /// <param name="slowest">The longest time for a kilometer.</param>
    /// <param name="fastest">The shortest time for a kilometer.</param>
    /// <param name="isAverage">Whether it is about the average of the step.</param>
    /// <returns>The alert.</returns>
    public static WorkoutAlert Pace(TimeSpan slowest, TimeSpan fastest, bool isAverage = false)
    {
        return Speed(ToSpeed(slowest), ToSpeed(fastest), isAverage);
    }

    private static double ToSpeed(TimeSpan perKilometer)
    {
        return 1000 / perKilometer.TotalSeconds;
    }
}

/// <summary>A plan that waits in the Workout app for its day.</summary>
public sealed record ScheduledWorkoutPlan
{
    /// <summary>The plan.</summary>
    public required WorkoutPlan Plan { get; init; }

    /// <summary>When, in the watch's time and to the minute.</summary>
    public required DateTime Date { get; init; }

    /// <summary>Whether the user has done it, or the app has marked it as done.</summary>
    public bool IsComplete { get; init; }
}
