namespace Watchious.Health;

/// <summary>What a WorkoutGoal is about.</summary>
// The numbers are what WatchiousHealthServices.java gets and what is kept in the app's data folder.
public enum WorkoutGoalKind
{
    /// <summary>How far the user comes, in meters.</summary>
    Distance = 0,

    /// <summary>The energy that the user burns, in kilocalories.</summary>
    EnergyBurned = 1,

    /// <summary>How long the user is active, without the pauses, in seconds.</summary>
    Time = 2,
}

/// <summary>What the user wants to reach in a workout, for WorkoutOptions.Goals. IHealthWorkoutService.GoalReached tells when.</summary>
/// <remarks>
/// <code>
/// Goals = [WorkoutGoal.Distance(5000), WorkoutGoal.Distance(1000, isRepeated: true)]
/// </code>
/// ⚠️ A goal for what the watch doesn't measure in the workout is never reached: WorkoutCapabilities.GetMetrics tells what it measures.
/// </remarks>
public sealed record WorkoutGoal
{
    internal WorkoutGoal(WorkoutGoalKind kind, double value, bool isRepeated)
    {
        if (!double.IsFinite(value) || value <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "A goal is more than 0.");
        }

        Kind = kind;
        Value = value;
        IsRepeated = isRepeated;
    }

    /// <summary>What it is about.</summary>
    public WorkoutGoalKind Kind { get; }

    /// <summary>How much of it: meters, kilocalories or seconds.</summary>
    public double Value { get; }

    /// <summary>Whether it is reached again each time that much is added.</summary>
    public bool IsRepeated { get; }

    /// <summary>A distance.</summary>
    /// <param name="meters">How far.</param>
    /// <param name="isRepeated">Such as at each kilometer.</param>
    /// <returns>The goal.</returns>
    public static WorkoutGoal Distance(double meters, bool isRepeated = false)
    {
        return new WorkoutGoal(WorkoutGoalKind.Distance, meters, isRepeated);
    }

    /// <summary>An energy. ⚠️ Wear OS counts the basal rate too, and an Apple Watch only what the user burns by moving.</summary>
    /// <param name="kilocalories">How much.</param>
    /// <param name="isRepeated">Such as at each 100 kilocalories.</param>
    /// <returns>The goal.</returns>
    public static WorkoutGoal EnergyBurned(double kilocalories, bool isRepeated = false)
    {
        return new WorkoutGoal(WorkoutGoalKind.EnergyBurned, kilocalories, isRepeated);
    }

    /// <summary>A time, in which pauses don't count.</summary>
    /// <param name="activeTime">How long.</param>
    /// <param name="isRepeated">Such as every five minutes.</param>
    /// <returns>The goal.</returns>
    public static WorkoutGoal Time(TimeSpan activeTime, bool isRepeated = false)
    {
        return new WorkoutGoal(WorkoutGoalKind.Time, activeTime.TotalSeconds, isRepeated);
    }
}

/// <summary>The user has reached a goal of the workout.</summary>
/// <param name="Goal">Which one.</param>
/// <param name="Count">
/// How often by now, such as 3 at the third kilometer. Always 1 for a goal that isn't repeated. When the watch tells several at once, only
/// the last one comes.
/// </param>
public sealed record WorkoutGoalReached(WorkoutGoal Goal, int Count)
{
    /// <summary>What the user has reached: meters, kilocalories or seconds.</summary>
    public double Value => Goal.Value * Count;
}

internal sealed record SavedGoal(WorkoutGoalKind Kind, double Value, bool IsRepeated, int Count);

// The goals of a running workout, and how often the user has reached each.
internal sealed class WorkoutGoals
{
    private readonly WorkoutGoal[] _goals;
    private readonly int[] _counts;

    public WorkoutGoals(IReadOnlyCollection<WorkoutGoal> goals)
    {
        _goals = [.. goals];
        _counts = new int[_goals.Length];
    }

    public WorkoutGoals(IReadOnlyCollection<SavedGoal> goals)
    {
        _goals = [.. goals.Select(goal => new WorkoutGoal(goal.Kind, goal.Value, goal.IsRepeated))];
        _counts = [.. goals.Select(goal => goal.Count)];
    }

    // Those that the user has reached since the last time.
    public IReadOnlyList<WorkoutGoalReached> Update(WorkoutGoalKind kind, double value)
    {
        List<WorkoutGoalReached> reached = [];
        for (var i = 0; i < _goals.Length; i++)
        {
            var goal = _goals[i];
            var count = (int)Math.Min(value / goal.Value, goal.IsRepeated ? int.MaxValue : 1);
            if (goal.Kind == kind && count > _counts[i])
            {
                _counts[i] = count;
                reached.Add(new WorkoutGoalReached(goal, count));
            }
        }

        return reached;
    }

    // How much longer the user has to be active for the next goal in time. Null without one.
    public TimeSpan? GetRest(TimeSpan activeTime)
    {
        TimeSpan? rest = null;
        for (var i = 0; i < _goals.Length; i++)
        {
            var goal = _goals[i];
            if (goal.Kind != WorkoutGoalKind.Time || !goal.IsRepeated && _counts[i] > 0)
            {
                continue;
            }

            var next = TimeSpan.FromSeconds(goal.Value * (_counts[i] + 1)) - activeTime;
            rest = rest < next ? rest : next;
        }

        return rest;
    }

    public List<SavedGoal> Save()
    {
        return [.. _goals.Zip(_counts, (goal, count) => new SavedGoal(goal.Kind, goal.Value, goal.IsRepeated, count))];
    }
}
