using System.Text.Json.Serialization;
using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

// A plan as WorkoutPlans.swift takes and returns it: PlanRecord there. Only the properties of its kind have values.
internal sealed record WorkoutPlanRecord(
    Guid Id,
    WorkoutPlanKind Kind,
    WorkoutPlanSportRecord? Sport = null,
    string? Name = null,
    WorkoutStepRecord? WarmUp = null,
    IReadOnlyList<WorkoutBlockRecord>? Blocks = null,
    WorkoutStepRecord? CoolDown = null,
    WorkoutGoalRecord? Goal = null,
    double? Distance = null,
    double? Seconds = null,
    IReadOnlyList<WorkoutPlanSportRecord>? Sports = null)
{
    // WorkoutKit ends the app for some values that make no sense, so they are refused here.
    public static WorkoutPlanRecord From(WorkoutPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return plan switch
        {
            CustomWorkoutPlan custom => new WorkoutPlanRecord(
                custom.Id,
                WorkoutPlanKind.Custom,
                WorkoutPlanSportRecord.From(custom.ActivityType, custom.Place),
                custom.Name,
                custom.WarmUp is null ? null : WorkoutStepRecord.From(custom.WarmUp),
                [.. custom.Blocks.Select(WorkoutBlockRecord.From)],
                custom.CoolDown is null ? null : WorkoutStepRecord.From(custom.CoolDown)),
            SingleGoalWorkoutPlan single => new WorkoutPlanRecord(
                single.Id,
                WorkoutPlanKind.SingleGoal,
                WorkoutPlanSportRecord.From(single.ActivityType, single.Place, single.SwimPlace),
                Goal: single.Goal is null ? null : WorkoutGoalRecord.From(single.Goal)),
            PacerWorkoutPlan pacer when pacer.Distance > 0 && double.IsFinite(pacer.Distance) && pacer.Time > TimeSpan.Zero => new WorkoutPlanRecord(
                pacer.Id,
                WorkoutPlanKind.Pacer,
                WorkoutPlanSportRecord.From(pacer.ActivityType, pacer.Place),
                Distance: pacer.Distance,
                Seconds: pacer.Time.TotalSeconds),
            SwimBikeRunWorkoutPlan { Sports.Count: > 0 } several => new WorkoutPlanRecord(
                several.Id,
                WorkoutPlanKind.SwimBikeRun,
                Name: several.Name,
                Sports: [.. several.Sports.Select(sport => WorkoutPlanSportRecord.From(sport.ActivityType, sport.Place, sport.SwimPlace))]),
            PacerWorkoutPlan => throw new ArgumentException("A pacer has a distance and a time above 0.", nameof(plan)),
            _ => throw new ArgumentException("A plan for several sports has at least one.", nameof(plan)),
        };
    }

    public WorkoutPlan ToPlan()
    {
        var sport = (Sport ?? WorkoutPlanSportRecord.None).ToSport();
        return Kind switch
        {
            WorkoutPlanKind.Custom => new CustomWorkoutPlan
            {
                Id = Id,
                ActivityType = sport.ActivityType,
                Place = sport.Place,
                Name = Name,
                WarmUp = WarmUp?.ToStep(),
                Blocks = [.. (Blocks ?? []).Select(block => block.ToBlock())],
                CoolDown = CoolDown?.ToStep(),
            },
            WorkoutPlanKind.Pacer => new PacerWorkoutPlan
            {
                Id = Id,
                ActivityType = sport.ActivityType,
                Place = sport.Place,
                Distance = Distance ?? 0,
                Time = TimeSpan.FromSeconds(Seconds ?? 0),
            },
            WorkoutPlanKind.SwimBikeRun => new SwimBikeRunWorkoutPlan
            {
                Id = Id,
                Name = Name,
                Sports = [.. (Sports ?? []).Select(record => record.ToSport())],
            },
            _ => new SingleGoalWorkoutPlan
            {
                Id = Id,
                ActivityType = sport.ActivityType,
                Place = sport.Place,
                SwimPlace = sport.SwimPlace,
                Goal = Goal?.ToGoal(),
            },
        };
    }
}

[JsonConverter(typeof(JsonStringEnumConverter<WorkoutPlanKind>))]
internal enum WorkoutPlanKind
{
    Custom,
    SingleGoal,
    Pacer,
    SwimBikeRun,
}

// Type is an HKWorkoutActivityType's raw value.
internal sealed record WorkoutPlanSportRecord(int Type, bool? IsIndoor = null, bool? IsPool = null)
{
    // HKWorkoutActivityType.other, for a plan without one.
    public static WorkoutPlanSportRecord None { get; } = new(3000);

    public static WorkoutPlanSportRecord From(ActivityType activityType, WorkoutPlace? place, SwimPlace? swimPlace = null)
    {
        var type = HealthKitActivityTypes.Find(activityType)
            ?? throw new NotSupportedException($"An Apple Watch has no {activityType}.");
        return new WorkoutPlanSportRecord(
            type.RawValue,
            type.IsIndoor ? true : place is null ? null : place == WorkoutPlace.Indoor,
            swimPlace is null ? null : swimPlace == Health.SwimPlace.Pool);
    }

    public WorkoutPlanSport ToSport()
    {
        return new WorkoutPlanSport
        {
            ActivityType = HealthKitActivityTypes.ToActivityType(Type, IsIndoor ?? false),
            Place = IsIndoor is null ? null : IsIndoor.Value ? WorkoutPlace.Indoor : WorkoutPlace.Outdoor,
            SwimPlace = IsPool is null ? null : IsPool.Value ? Health.SwimPlace.Pool : Health.SwimPlace.OpenWater,
        };
    }
}

internal sealed record WorkoutBlockRecord(IReadOnlyList<WorkoutStepRecord> Steps, int Repeat)
{
    public static WorkoutBlockRecord From(WorkoutBlock block)
    {
        if (block.Steps.Count == 0 || block.Repeat < 1)
        {
            throw new ArgumentException("A block has at least one step, and is done at least once.", nameof(block));
        }

        return new WorkoutBlockRecord([.. block.Steps.Select(WorkoutStepRecord.From)], block.Repeat);
    }

    public WorkoutBlock ToBlock()
    {
        return new WorkoutBlock
        {
            Steps =
            [
                .. Steps.Select(step => new IntervalStep
                {
                    Goal = step.Goal?.ToGoal(),
                    Alert = step.Alert?.ToAlert(),
                    Name = step.Name,
                    IsRecovery = step.IsRecovery,
                }),
            ],
            Repeat = Repeat,
        };
    }
}

internal sealed record WorkoutStepRecord(bool IsRecovery, WorkoutGoalRecord? Goal = null, WorkoutAlertRecord? Alert = null, string? Name = null)
{
    public static WorkoutStepRecord From(WorkoutStep step)
    {
        return new WorkoutStepRecord(
            step is IntervalStep interval && interval.IsRecovery,
            step.Goal is null ? null : WorkoutGoalRecord.From(step.Goal),
            step.Alert is null ? null : new WorkoutAlertRecord(step.Alert.Kind, step.Alert.Minimum, step.Alert.Maximum, step.Alert.IsAverage),
            step.Name);
    }

    public WorkoutStep ToStep()
    {
        return new WorkoutStep { Goal = Goal?.ToGoal(), Alert = Alert?.ToAlert(), Name = Name };
    }
}

// Value is in meters, kilocalories or seconds.
internal sealed record WorkoutGoalRecord(
    [property: JsonConverter(typeof(JsonStringEnumConverter<WorkoutGoalKind>))] WorkoutGoalKind Kind,
    double Value)
{
    public static WorkoutGoalRecord From(WorkoutGoal goal)
    {
        return goal.IsRepeated
            ? throw new ArgumentException($"A plan's goal can't be repeated. Repeat a {nameof(WorkoutBlock)} instead.", nameof(goal))
            : new WorkoutGoalRecord(goal.Kind, goal.Value);
    }

    public WorkoutGoal ToGoal()
    {
        return new WorkoutGoal(Kind, Value, isRepeated: false);
    }
}

internal sealed record WorkoutAlertRecord(
    [property: JsonConverter(typeof(JsonStringEnumConverter<WorkoutAlertKind>))] WorkoutAlertKind Kind,
    double Minimum,
    double Maximum,
    bool IsAverage)
{
    public WorkoutAlert ToAlert()
    {
        return new WorkoutAlert(Kind, Minimum, Maximum, IsAverage);
    }
}

// Date is the year, the month, the day, the hour and the minute in the watch's time.
internal sealed record ScheduledWorkoutPlanRecord(WorkoutPlanRecord Plan, IReadOnlyList<int> Date, bool IsComplete = false)
{
    public static ScheduledWorkoutPlanRecord From(WorkoutPlan plan, DateTime date)
    {
        var local = date.Kind == DateTimeKind.Utc ? date.ToLocalTime() : date;
        return new ScheduledWorkoutPlanRecord(WorkoutPlanRecord.From(plan), [local.Year, local.Month, local.Day, local.Hour, local.Minute]);
    }

    public DateTime ToDate()
    {
        return new DateTime(Date[0], Date[1], Date[2], Date[3], Date[4], 0, DateTimeKind.Local);
    }

    public ScheduledWorkoutPlan ToScheduled()
    {
        return new ScheduledWorkoutPlan { Plan = Plan.ToPlan(), Date = ToDate(), IsComplete = IsComplete };
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(WorkoutPlanRecord))]
[JsonSerializable(typeof(ScheduledWorkoutPlanRecord))]
[JsonSerializable(typeof(IReadOnlyList<ScheduledWorkoutPlanRecord>))]
[JsonSerializable(typeof(IReadOnlyList<int>))]
internal sealed partial class WorkoutPlansJson : JsonSerializerContext;
