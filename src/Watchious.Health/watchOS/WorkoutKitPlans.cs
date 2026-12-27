using System.Runtime.InteropServices;
using System.Text.Json;
using Watchious.Essentials;

namespace Watchious.Health;

// Plans for the Workout app through the SwiftUI host (watchOS/WorkoutPlans.swift).
internal sealed partial class WorkoutKitPlans : IAppleWorkoutPlanBackend
{
    // WorkoutPlans.swift's code for a plan that the Workout app doesn't take.
    private const int NotSupported = -2;

    public int MaximumScheduled => GetMaximum();

    public Task OpenAsync(WorkoutPlanRecord plan)
    {
        var json = JsonSerializer.Serialize(plan, WorkoutPlansJson.Default.WorkoutPlanRecord);
        return AskAsync(token => Open(json, token));
    }

    public async Task<PermissionStatus> RequestPermissionAsync()
    {
        var json = await AskAsync(RequestPermission);
        // WorkoutScheduler.AuthorizationState
        return JsonSerializer.Deserialize(json, WorkoutPlansJson.Default.IReadOnlyListInt32)?.FirstOrDefault() switch
        {
            1 => PermissionStatus.Restricted,
            2 => PermissionStatus.Denied,
            3 => PermissionStatus.Granted,
            _ => PermissionStatus.Unknown,
        };
    }

    public Task ScheduleAsync(ScheduledWorkoutPlanRecord scheduled)
    {
        return ChangeAsync(PlanChange.Schedule, scheduled);
    }

    public async Task<IReadOnlyList<ScheduledWorkoutPlanRecord>> GetScheduledAsync()
    {
        var json = await AskAsync(GetScheduled);
        return JsonSerializer.Deserialize(json, WorkoutPlansJson.Default.IReadOnlyListScheduledWorkoutPlanRecord) ?? [];
    }

    public Task RemoveAsync(ScheduledWorkoutPlanRecord scheduled)
    {
        return ChangeAsync(PlanChange.Remove, scheduled);
    }

    public Task MarkCompleteAsync(ScheduledWorkoutPlanRecord scheduled)
    {
        return ChangeAsync(PlanChange.MarkComplete, scheduled);
    }

    private static Task ChangeAsync(PlanChange change, ScheduledWorkoutPlanRecord scheduled)
    {
        var json = JsonSerializer.Serialize(scheduled, WorkoutPlansJson.Default.ScheduledWorkoutPlanRecord);
        return AskAsync(token => Change((int)change, json, token));
    }

    private static async Task<string> AskAsync(Action<long> ask)
    {
        try
        {
            return await HealthKitAnswers.AskAsync(ask);
        }
        catch (HealthKitException exception) when (exception.Code == NotSupported)
        {
            throw new NotSupportedException(exception.Message, exception);
        }
    }

    // What watchious_health_change_plan does.
    private enum PlanChange
    {
        Schedule = 0,
        Remove = 1,
        MarkComplete = 2,
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_health_get_maximum_plans")]
    private static partial int GetMaximum();

    [LibraryImport("__Internal", EntryPoint = "watchious_health_open_plan", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void Open(string plan, long token);

    // Answers with the state in a list.
    [LibraryImport("__Internal", EntryPoint = "watchious_health_request_plan_permission")]
    private static partial void RequestPermission(long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_get_plans")]
    private static partial void GetScheduled(long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_change_plan", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void Change(int change, string scheduled, long token);
}
