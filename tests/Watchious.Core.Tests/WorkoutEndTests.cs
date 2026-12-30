using Kebechet.Types.Health.Constants;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Essentials;
using Watchious.Health;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class WorkoutEndTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "watchious-tests-" + Guid.NewGuid().ToString("N"));
    private EndedWorkouts? _endedWorkouts;

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public async Task WorkoutEnded_WhenAnotherAppTakesOver_CarriesWhatWasMeasured()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        var health = CreateHealth(backend);
        using var ended = new EndedListener(health);
        await health.Activity.Start(ActivityType.Running, "Morning run");
        backend.SendHeartRate(120);
        backend.SendHeartRate(140);
        var end = DateTimeOffset.UtcNow.AddSeconds(30);

        // Act
        backend.EndFromThePlatform(WorkoutEndReason.OtherApp, end);
        var args = await ended.NextAsync();

        // Assert
        args.Reason.ShouldBe(WorkoutEndReason.OtherApp);
        args.Workout.Title.ShouldBe("Morning run");
        args.Workout.AverageHeartRate.ShouldBe(130);
        args.Workout.EndTime.ShouldBe(end);
        var active = await health.Activity.GetActive();
        active.ShouldBeNull();
    }

    [Fact]
    public async Task WorkoutEnded_WhilePaused_EndsThePauseWithTheWorkout()
    {
        // Arrange
        var backend = new FakeHealthBackend { ReportsStates = false };
        var health = CreateHealth(backend);
        using var ended = new EndedListener(health);
        await health.Activity.Start(ActivityType.Running);
        var pause = DateTimeOffset.UtcNow.AddSeconds(60);

        // Act
        backend.ReportState(WorkoutSessionState.Paused, pause);
        backend.EndFromThePlatform(WorkoutEndReason.System, pause.AddSeconds(40));
        var args = await ended.NextAsync();

        // Assert
        args.Workout.Metadata![WorkoutMetadata.PausedDurationSeconds].ShouldBe(40.0);
    }

    [Fact]
    public async Task WorkoutEnded_ThroughEnd_ComesOnceWithTheReturnedWorkout()
    {
        // Arrange
        var backend = new FakeHealthBackend { Meanwhile = backend => backend.EndFromThePlatform(WorkoutEndReason.User) };
        var health = CreateHealth(backend);
        using var ended = new EndedListener(health);
        backend.IsMeanwhileActive = false;
        await health.Activity.Start(ActivityType.Running);
        backend.IsMeanwhileActive = true;

        // Act
        var workout = await health.Activity.End();
        var args = await ended.NextAsync();
        await DeliverAsync();

        // Assert
        args.Reason.ShouldBe(WorkoutEndReason.User);
        args.Workout.Id.ShouldBe(workout!.Id);
        ended.Count.ShouldBe(1);
    }

    [Fact]
    public async Task WorkoutEnded_AfterUnsubscribing_ReachesNoOne()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        var health = CreateHealth(backend);
        var ended = new EndedListener(health);
        await health.Activity.Start(ActivityType.Running);

        // Act
        ended.Dispose();
        backend.EndFromThePlatform();
        await DeliverAsync();

        // Assert
        ended.Count.ShouldBe(0);
    }

    [Fact]
    public async Task WorkoutEnded_WithNobodyListening_WaitsForASubscriber()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        var health = CreateHealth(backend);
        await health.Activity.Start(ActivityType.Hiking);
        backend.EndFromThePlatform(WorkoutEndReason.PermissionLost);
        await DeliverAsync();

        // Act
        using var ended = new EndedListener(CreateHealth(new FakeHealthBackend()));
        var args = await ended.NextAsync();

        // Assert
        args.Workout.ActivityType.ShouldBe(ActivityType.Hiking);
        args.Reason.ShouldBe(WorkoutEndReason.PermissionLost);
    }

    [Fact]
    public async Task WorkoutEnded_ThroughEndWithNobodyListening_IsNotKept()
    {
        // Arrange
        var health = CreateHealth(new FakeHealthBackend());
        await health.Activity.Start(ActivityType.Hiking);

        // Act
        await health.Activity.End();
        using var ended = new EndedListener(health);
        await DeliverAsync();

        // Assert
        ended.Count.ShouldBe(0);
    }

    [Fact]
    public async Task WorkoutHandler_ThatThrows_GetsTheWorkoutAgainAtTheNextStart()
    {
        // Arrange
        var failures = new List<string>();
        var log = new WorkoutLog { FailuresLeft = 1 };
        var backend = new FakeHealthBackend();
        var health = CreateHealth(backend, log: log, events: new WatchEvents((name, _) => failures.Add(name)));
        await health.Activity.Start(ActivityType.Running);

        // Act
        backend.EndFromThePlatform(WorkoutEndReason.Failed);
        await DeliverAsync();
        var workoutsBefore = log.Workouts.ToList();
        CreateHealth(new FakeHealthBackend(), log: log);
        await DeliverAsync();
        CreateHealth(new FakeHealthBackend(), log: log);
        await DeliverAsync();

        // Assert
        failures.ShouldBe(["IWorkoutHandler.OnWorkoutEndedAsync"]);
        workoutsBefore.ShouldBeEmpty();
        log.Workouts.ShouldBe([(ActivityType.Running, WorkoutEndReason.Failed)]);
    }

    [Fact]
    public async Task WorkoutHandler_ForAWorkoutThatEndedWhileTheAppWasGone_GetsItUntilTheLastSave()
    {
        // Arrange
        var start = DateTimeOffset.UtcNow.AddHours(-2);
        var store = new MemoryWorkoutStore
        {
            Saved = new SavedWorkout(
                "workout-1", ActivityType.Running, null, start, WorkoutSessionState.Running, [], 2, 300, 160, 140, start.AddMinutes(20)),
        };
        var log = new WorkoutLog();
        var health = CreateHealth(new FakeHealthBackend { IsStillRunning = false }, store, log);

        // Act
        var active = await health.Activity.GetActive();
        await DeliverAsync();

        // Assert
        active.ShouldBeNull();
        log.Workouts.ShouldBe([(ActivityType.Running, WorkoutEndReason.AppStopped)]);
        log.Last!.EndTime.ShouldBe(start.AddMinutes(20));
        log.Last.AverageHeartRate.ShouldBe(150);
        store.Saved.ShouldBeNull();
    }

    [Fact]
    public async Task End_WhenTheWatchEndedTheWorkoutJustBefore_ReturnsIt()
    {
        // Arrange
        var failures = new List<string>();
        var backend = new FakeHealthBackend { EndError = new InvalidOperationException("No exercise is running."), IsStillRunning = false };
        var health = CreateHealth(backend, events: new WatchEvents((name, _) => failures.Add(name)));
        await health.Activity.Start(ActivityType.Running);

        // Act
        var workout = await health.Activity.End();

        // Assert
        workout.ShouldNotBeNull();
        failures.ShouldBe(["IHealthWorkoutService.End"]);
        var active = await health.Activity.GetActive();
        active.ShouldBeNull();
    }

    [Fact]
    public async Task End_WhenTheWorkoutRunsOn_ThrowsAndKeepsIt()
    {
        // Arrange
        var backend = new FakeHealthBackend { EndError = new InvalidOperationException("Busy"), IsStillRunning = true };
        var health = CreateHealth(backend);
        await health.Activity.Start(ActivityType.Running);

        // Act
        var end = () => health.Activity.End();

        // Assert
        await end.ShouldThrowAsync<InvalidOperationException>();
        var isRunning = await health.Activity.IsRunning();
        isRunning.ShouldBeTrue();
    }

    [Fact]
    public async Task Start_WhileAnotherAppsWorkoutRuns_StartsOnlyWhenToldToReplaceIt()
    {
        // Arrange
        var backend = new FakeHealthBackend { IsOtherAppsWorkoutRunning = true };
        var health = CreateHealth(backend);

        // Act
        var start = () => health.Activity.Start(ActivityType.Running);
        var exception = await start.ShouldThrowAsync<WorkoutStartException>();
        var activeAfterRefusal = await health.Activity.GetActive();
        await health.Activity.Start(ActivityType.Running, options: new WorkoutOptions { ReplaceOtherAppsWorkout = true });

        // Assert
        exception.Error.ShouldBe(WorkoutStartError.OtherAppsWorkoutRunning);
        activeAfterRefusal.ShouldBeNull();
        var isRunning = await health.Activity.IsRunning();
        isRunning.ShouldBeTrue();
    }

    [Fact]
    public async Task Start_WhenTheWatchEndsTheWorkoutMeanwhile_StartsAndEndsIt()
    {
        // Arrange
        var health = CreateHealth(new FakeHealthBackend { Meanwhile = backend => backend.EndFromThePlatform() });
        using var ended = new EndedListener(health);

        // Act
        await health.Activity.Start(ActivityType.Running);
        var args = await ended.NextAsync();

        // Assert
        args.Reason.ShouldBe(WorkoutEndReason.OtherApp);
        var active = await health.Activity.GetActive();
        active.ShouldBeNull();
    }

    [Fact]
    public async Task Pause_CompletesWhenTheWatchSaysSo()
    {
        // Arrange
        var backend = new FakeHealthBackend { ReportsStates = false };
        var health = CreateHealth(backend);
        await health.Activity.Start(ActivityType.Running);

        // Act
        var pause = health.Activity.Pause();
        var isPausedBefore = await health.Activity.IsPaused();
        var isCompletedBefore = pause.IsCompleted;
        backend.ReportState(WorkoutSessionState.Paused);
        await pause.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Assert
        isPausedBefore.ShouldBeFalse();
        isCompletedBefore.ShouldBeFalse();
        var isPaused = await health.Activity.IsPaused();
        isPaused.ShouldBeTrue();
    }

    [Fact]
    public async Task Pause_TheWatchIgnores_TimesOut()
    {
        // Arrange
        var health = CreateHealth(new FakeHealthBackend { ReportsStates = false });
        health.StateChangeTime = TimeSpan.FromMilliseconds(50);
        await health.Activity.Start(ActivityType.Running);

        // Act
        var pause = health.Activity.Pause;

        // Assert
        var exception = await pause.ShouldThrowAsync<TimeoutException>();
        exception.Message.ShouldBe("The watch still says that the workout is running.");
    }

    [Fact]
    public async Task Pause_WhenTheWorkoutEndsMeanwhile_Throws()
    {
        // Arrange
        var backend = new FakeHealthBackend { ReportsStates = false };
        var health = CreateHealth(backend);
        await health.Activity.Start(ActivityType.Running);

        // Act
        var pause = health.Activity.Pause();
        backend.EndFromThePlatform();

        // Assert
        await pause.ShouldThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task StateChanged_WhenTheWatchPausesTheWorkoutItself_TellsTheApp()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        var health = CreateHealth(backend);
        var states = new List<WorkoutSessionState>();
        void OnStateChanged(object? sender, WorkoutSession session) => states.Add(session.State);
        health.Activity.StateChanged += OnStateChanged;
        await health.Activity.Start(ActivityType.Running);

        // Act
        backend.ReportState(WorkoutSessionState.Running);
        backend.ReportState(WorkoutSessionState.Paused);
        backend.ReportState(WorkoutSessionState.Paused);
        health.Activity.StateChanged -= OnStateChanged;
        backend.ReportState(WorkoutSessionState.Running);

        // Assert
        states.ShouldBe([WorkoutSessionState.Running, WorkoutSessionState.Paused]);
        var isRunning = await health.Activity.IsRunning();
        isRunning.ShouldBeTrue();
    }

    [Fact]
    public async Task NewService_WhenTheWatchPausedTheWorkoutMeanwhile_ShowsItPaused()
    {
        // Arrange
        var start = DateTimeOffset.UtcNow.AddMinutes(-20);
        var store = new MemoryWorkoutStore
        {
            Saved = new SavedWorkout("workout-1", ActivityType.Running, null, start, WorkoutSessionState.Running, [], 0, 0, null, null, start),
        };
        var backend = new FakeHealthBackend
        {
            IsStillRunning = true,
            Meanwhile = backend => backend.ReportState(WorkoutSessionState.Paused, start.AddMinutes(5)),
        };

        // Act
        var health = CreateHealth(backend, store);
        var active = await health.Activity.GetActive();

        // Assert
        active!.State.ShouldBe(WorkoutSessionState.Paused);
        active.PauseIntervals.ShouldHaveSingleItem().Start.ShouldBe(start.AddMinutes(5));
        store.Saved.Pauses.ShouldHaveSingleItem();
    }

    // Also for a handler that gets the workout only at the app's next start.
    [Fact]
    public async Task Workout_NamesTheWatchThatMeasuredIt()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        var log = new WorkoutLog { FailuresLeft = 1 };
        var health = CreateHealth(backend, log: log, events: new WatchEvents((_, _) => { }), device: new RoundWatch());
        await health.Activity.Start(ActivityType.Running);

        // Act
        var workout = await health.Activity.End();
        await DeliverAsync();
        CreateHealth(new FakeHealthBackend(), log: log);
        await DeliverAsync();

        // Assert
        foreach (var device in new[] { workout!.Device!, log.Last!.Device! })
        {
            (device.DeviceType, device.Manufacturer, device.Model).ShouldBe(("Watch", "Kebechet", "Round"));
        }
    }

    private HealthService CreateHealth(FakeHealthBackend backend, IWorkoutStore? store = null, WorkoutLog? log = null, WatchEvents? events = null, IDeviceInfo? device = null)
    {
        events ??= TestWatchEvents.Unguarded;
        var services = new ServiceCollection();
        if (log is not null)
        {
            services.AddSingleton(log);
            services.AddWorkoutHandler<LoggingHandler>();
        }

        _endedWorkouts = new EndedWorkouts(services.BuildServiceProvider(), events, Path.Combine(_folder, "ended.json"));
        return HealthTests.CreateHealth(backend, store, endedWorkouts: _endedWorkouts, events: events, device: device);
    }

    // Completes after everything that the last service has to deliver so far.
    private Task DeliverAsync()
    {
        return _endedWorkouts!.DeliverAsync();
    }

    // Collects WorkoutEnded, which comes on a thread pool thread.
    private sealed class EndedListener : IDisposable
    {
        private readonly HealthService _health;
        private readonly TaskCompletionSource<WorkoutEndedEventArgs> _next = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _count;

        public EndedListener(HealthService health)
        {
            _health = health;
            health.WorkoutEnded += OnEnded;
        }

        public int Count => Volatile.Read(ref _count);

        public Task<WorkoutEndedEventArgs> NextAsync()
        {
            return _next.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }

        public void Dispose()
        {
            _health.WorkoutEnded -= OnEnded;
        }

        private void OnEnded(object? sender, WorkoutEndedEventArgs args)
        {
            Interlocked.Increment(ref _count);
            _next.TrySetResult(args);
        }
    }

    private sealed class RoundWatch : IDeviceInfo
    {
        public WatchPlatform Platform => WatchPlatform.WearOS;

        public string Manufacturer => "Kebechet";

        public string Model => "Round";

        public string Name => "The user's watch";

        public DeviceIdiom Idiom => DeviceIdiom.Watch;

        public DeviceType DeviceType => DeviceType.Physical;

        public Version OSVersion => new(6, 0);

        public bool IsRoundScreen => true;

        public WatchSide? WristSide => null;

        public WatchSide? CrownSide => null;
    }

    private sealed class WorkoutLog
    {
        public int FailuresLeft { get; set; }

        public List<(ActivityType Activity, WorkoutEndReason Reason)> Workouts { get; } = [];

        public Kebechet.Types.Health.Models.Metrics.WorkoutDto? Last { get; set; }
    }

    private sealed class LoggingHandler(WorkoutLog log) : IWorkoutHandler
    {
        public Task OnWorkoutEndedAsync(WorkoutEndedEventArgs ended, CancellationToken cancellationToken)
        {
            if (log.FailuresLeft > 0)
            {
                log.FailuresLeft--;
                throw new IOException("The disk is full.");
            }

            log.Workouts.Add((ended.Workout.ActivityType, ended.Reason));
            log.Last = ended.Workout;
            return Task.CompletedTask;
        }
    }
}
