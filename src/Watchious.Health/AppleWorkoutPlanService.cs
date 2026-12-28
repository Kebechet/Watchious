using Watchious.Essentials;

namespace Watchious.Health;

// WorkoutKit. Every call throws InvalidOperationException when the watch refuses, and NotSupportedException for a plan that the
// Workout app doesn't take.
internal interface IAppleWorkoutPlanBackend
{
    int MaximumScheduled { get; }

    Task OpenAsync(WorkoutPlanRecord plan);

    Task<PermissionStatus> RequestPermissionAsync();

    Task ScheduleAsync(ScheduledWorkoutPlanRecord scheduled);

    Task<IReadOnlyList<ScheduledWorkoutPlanRecord>> GetScheduledAsync();

    Task RemoveAsync(ScheduledWorkoutPlanRecord scheduled);

    Task MarkCompleteAsync(ScheduledWorkoutPlanRecord scheduled);
}

// Without a backend everywhere but on an Apple Watch.
internal sealed class AppleWorkoutPlanService(IAppleWorkoutPlanBackend? backend) : IAppleWorkoutPlanService
{
    public bool IsSupported => backend is not null;

    public int MaximumScheduled => backend?.MaximumScheduled ?? 0;

    private IAppleWorkoutPlanBackend Plans => backend ?? throw new FeatureNotSupportedException(
        $"Only an Apple Watch takes plans for its Workout app. Check {nameof(IAppleWorkoutPlanService)}.{nameof(IsSupported)}.");

    public Task OpenInWorkoutApp(WorkoutPlan plan)
    {
        return Plans.OpenAsync(WorkoutPlanRecord.From(plan));
    }

    public Task<PermissionStatus> RequestPermission()
    {
        return Plans.RequestPermissionAsync();
    }

    public async Task<ScheduledWorkoutPlan> Schedule(WorkoutPlan plan, DateTime date)
    {
        var plans = Plans;
        var record = ScheduledWorkoutPlanRecord.From(plan, date);
        var permission = await plans.RequestPermissionAsync();
        if (permission != PermissionStatus.Granted)
        {
            throw new PermissionException("The user hasn't allowed the app to schedule workouts.");
        }

        var scheduled = await plans.GetScheduledAsync();
        if (scheduled.Count >= plans.MaximumScheduled)
        {
            throw new InvalidOperationException(
                $"The watch keeps at most {plans.MaximumScheduled} plans of an app. Remove one first, such as one that is complete.");
        }

        await plans.ScheduleAsync(record);

        // WorkoutKit reports no error for a plan that it drops, such as a custom one without blocks.
        scheduled = await plans.GetScheduledAsync();
        if (!scheduled.Any(kept => kept.Plan.Id == plan.Id && kept.Date.SequenceEqual(record.Date)))
        {
            throw new InvalidOperationException(
                "The Workout app didn't take the plan. It takes no custom plan without blocks, and not every goal for every activity.");
        }

        return new ScheduledWorkoutPlan { Plan = plan, Date = record.ToDate() };
    }

    public async Task<IReadOnlyList<ScheduledWorkoutPlan>> GetScheduled()
    {
        var scheduled = await Plans.GetScheduledAsync();
        return [.. scheduled.Select(record => record.ToScheduled()).OrderBy(plan => plan.Date)];
    }

    public Task Remove(ScheduledWorkoutPlan scheduled)
    {
        return Plans.RemoveAsync(ScheduledWorkoutPlanRecord.From(scheduled.Plan, scheduled.Date));
    }

    public Task MarkComplete(ScheduledWorkoutPlan scheduled)
    {
        return Plans.MarkCompleteAsync(ScheduledWorkoutPlanRecord.From(scheduled.Plan, scheduled.Date));
    }
}
