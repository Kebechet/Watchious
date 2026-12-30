using System.Text.Json.Serialization;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Extensions;
using Kebechet.Types.Health.Models;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;

namespace Watchious.Health;

// Finished workouts on their way to the app: first to the IWorkoutHandlers and then to IHealthWorkoutService.WorkoutEnded. A
// workout that the watch ended waits in a file until the app takes it, which may be only at the app's next start.
internal sealed class EndedWorkouts(IServiceProvider services, WatchEvents events, string? path = null, RouteFiles? routes = null)
{
    // An app that takes none must not collect them forever.
    private const int MaxWaiting = 10;

    private readonly Lock _lock = new();
    private readonly JsonListFile<EndedWorkout>? _file = path is null
        ? null
        : new JsonListFile<EndedWorkout>(path, EndedWorkoutsJsonContext.Default.ListEndedWorkout);
    private readonly HashSet<string> _failedIds = [];
    private List<EndedWorkout>? _waiting;
    private Task _lastDelivery = Task.CompletedTask;
    private EventHandler<WorkoutEndedEventArgs>? _ended;

    // How long a handler gets before its token is cancelled: the watch gives an app only a short time after its workout.
    public TimeSpan HandlerTime { get; set; } = TimeSpan.FromSeconds(8);

    public event EventHandler<WorkoutEndedEventArgs>? Ended
    {
        add
        {
            lock (_lock)
            {
                _ended += value;
            }

            _ = DeliverAsync();
        }

        remove
        {
            lock (_lock)
            {
                _ended -= value;
            }
        }
    }

    private bool HasHandlers => services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(IWorkoutHandler));

    public static EndedWorkouts InAppData(IServiceProvider services, WatchEvents events)
    {
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new EndedWorkouts(services, events, Path.Combine(folder, "Watchious", "ended-workouts.json"), RouteFiles.InAppData());
    }

    public void Add(EndedWorkout workout)
    {
        lock (_lock)
        {
            // End gives this one to its caller, so it isn't lost when nobody listens.
            if (workout.Reason == WorkoutEndReason.User && _ended is null && !HasHandlers)
            {
                routes?.Delete(workout.Workout.Id);
                return;
            }

            var waiting = Load();
            waiting.Add(workout);
            if (waiting.Count > MaxWaiting)
            {
                routes?.Delete(waiting[0].Workout.Id);
                waiting.RemoveAt(0);
            }

            Save();
        }

        _ = DeliverAsync();
    }

    // The workouts that nobody has taken yet, also from an earlier run of the app, one after the other.
    public Task DeliverAsync()
    {
        lock (_lock)
        {
            var previous = _lastDelivery;
            return _lastDelivery = Task.Run(async () =>
            {
                await previous;
                await events.RunAsync(DeliverWaitingAsync, nameof(IHealthWorkoutService.WorkoutEnded));
            });
        }
    }

    private async Task DeliverWaitingAsync()
    {
        EndedWorkout[] waiting;
        lock (_lock)
        {
            waiting = [.. Load().Where(workout => !_failedIds.Contains(workout.Workout.Id))];
        }

        foreach (var workout in waiting)
        {
            // Without a handler and a subscriber it goes on waiting.
            if (_ended is null && !HasHandlers)
            {
                return;
            }

            var args = workout.ToEventArgs(workout.Route ?? routes?.Load(workout.Workout.Id) ?? []);
            var isHandled = await events.RunHandlersAsync<IWorkoutHandler>(
                services,
                HandlerTime,
                $"{nameof(IWorkoutHandler)}.{nameof(IWorkoutHandler.OnWorkoutEndedAsync)}",
                (handler, cancellationToken) => handler.OnWorkoutEndedAsync(args, cancellationToken));
            events.Raise(_ended, this, args, nameof(IHealthWorkoutService.WorkoutEnded));
            if (!isHandled)
            {
                _failedIds.Add(workout.Workout.Id);
                continue;
            }

            lock (_lock)
            {
                Load().RemoveAll(other => other.Workout.Id == workout.Workout.Id);
                Save();
            }

            routes?.Delete(workout.Workout.Id);
        }
    }

    private List<EndedWorkout> Load()
    {
        return _waiting ??= _file?.Load() ?? [];
    }

    private void Save()
    {
        try
        {
            _file?.Save(_waiting!);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // It is delivered all the same, just not after a restart of the app.
            events.ReportFailure(nameof(IHealthWorkoutService.WorkoutEnded), exception);
        }
    }
}

internal sealed record EndedWorkout(
    SavedWorkout Workout,
    WorkoutEndReason Reason,
    DateTimeOffset EndTime,
    HealthDataSdk DataSdk,
    string? DataOrigin)
{
    // Null after a restart of the app, when only RouteFiles has it.
    [JsonIgnore]
    public IReadOnlyList<Location>? Route { get; init; }

    public DeviceDetail? Device { get; init; }

    public WorkoutEndedEventArgs ToEventArgs(IReadOnlyList<Location> route)
    {
        // A pause that was still going on ended with the workout.
        List<DateRange> pauses = [.. Workout.Pauses.Select(pause => new DateRange(pause.Start, pause.End ?? EndTime))];
        var session = new WorkoutSession(
            Workout.Id, Workout.ActivityType, Workout.Title, DataOrigin, Workout.StartTime, WorkoutSessionState.Ended, pauses);
        var workout = session.ToWorkoutDto(
            DataSdk,
            EndTime,
            Workout.EnergyBurned,
            Workout.Distance,
            averageHeartRate: Workout.HeartRateCount == 0 ? null : Workout.HeartRateSum / Workout.HeartRateCount,
            maxHeartRate: Workout.MaxHeartRate,
            minHeartRate: Workout.MinHeartRate,
            device: Device);
        return new WorkoutEndedEventArgs(workout, Reason) { Route = route, Laps = Workout.Laps ?? [] };
    }
}

[JsonSerializable(typeof(List<EndedWorkout>))]
internal sealed partial class EndedWorkoutsJsonContext : JsonSerializerContext;
