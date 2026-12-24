using Kebechet.Types.Health.Constants;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Enums.Errors;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Essentials;
using Watchious.Health;
using Xunit;

namespace Watchious.Core.Tests;

public class HealthTests
{
    [Fact]
    public async Task Workout_GoesThroughRunningPausedAndEnded()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        var health = CreateHealth(backend);
        var states = new List<WorkoutSessionState?>();

        // Act
        await health.Activity.Start(ActivityType.Running, "Morning run");
        states.Add((await health.Activity.GetActive())?.State);
        await health.Activity.Pause();
        states.Add((await health.Activity.GetActive())?.State);
        var isPaused = await health.Activity.IsPaused();
        await health.Activity.Resume();
        var isRunning = await health.Activity.IsRunning();
        var workout = await health.Activity.End();

        // Assert
        states.ShouldBe([WorkoutSessionState.Running, WorkoutSessionState.Paused]);
        isPaused.ShouldBeTrue();
        isRunning.ShouldBeTrue();
        backend.Calls.ShouldBe(["start Running", "pause", "resume", "end"]);
        workout!.ActivityType.ShouldBe(ActivityType.Running);
        workout.Title.ShouldBe("Morning run");
        workout.DataSdk.ShouldBe(HealthDataSdk.GoogleHealthServices);
        workout.DataOrigin.ShouldBe("com.kebechet.watch");
        workout.Metadata![WorkoutMetadata.PauseCount].ShouldBe(1);
        (await health.Activity.GetActive()).ShouldBeNull();
    }

    [Fact]
    public async Task HeartRateReceived_DuringAWorkout_CarriesTheUnitAndOriginOfMauiHealth()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        var health = CreateHealth(backend);
        var received = new List<HeartRateDto>();
        void OnHeartRate(object? sender, HeartRateDto heartRate) => received.Add(heartRate);
        health.Activity.HeartRateReceived += OnHeartRate;
        await health.Activity.Start(ActivityType.Running);

        // Act
        backend.SendHeartRate(128);
        health.Activity.HeartRateReceived -= OnHeartRate;

        // Assert
        received.ShouldHaveSingleItem();
        received[0].Unit.ShouldBe(Units.BeatsPerMinute);
        received[0].DataOrigin.ShouldBe("com.kebechet.watch");
        received[0].DataSdk.ShouldBe(HealthDataSdk.GoogleHealthServices);
    }

    [Fact]
    public async Task End_SummarizesTheHeartRateOfTheWorkout()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        var health = CreateHealth(backend);
        var received = new List<double>();
        void OnHeartRate(object? sender, HeartRateDto heartRate) => received.Add(heartRate.BeatsPerMinute);
        health.Activity.HeartRateReceived += OnHeartRate;
        await health.Activity.Start(ActivityType.Cycling);

        // Act
        backend.SendHeartRate(120);
        backend.SendHeartRate(150);
        backend.SendHeartRate(135);
        var workout = await health.Activity.End();
        backend.SendHeartRate(90);
        health.Activity.HeartRateReceived -= OnHeartRate;

        // Assert
        received.ShouldBe([120, 150, 135]);
        workout!.AverageHeartRate.ShouldBe(135);
        workout.MaxHeartRate.ShouldBe(150);
        workout.MinHeartRate.ShouldBe(120);
        backend.HeartRateReceived.ShouldBeNull();
    }

    [Fact]
    public async Task Start_WhileAWorkoutRuns_Throws()
    {
        // Arrange
        var health = CreateHealth(new FakeHealthBackend());
        await health.Activity.Start(ActivityType.Walking);

        // Act
        var startAgain = () => health.Activity.Start(ActivityType.Running);

        // Assert
        await startAgain.ShouldThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Start_TheWatchRefuses_LeavesNoWorkout()
    {
        // Arrange
        var health = CreateHealth(new FakeHealthBackend { StartError = new InvalidOperationException("No sensors") });

        // Act
        var start = () => health.Activity.Start(ActivityType.Walking);

        // Assert
        await start.ShouldThrowAsync<InvalidOperationException>();
        (await health.Activity.GetActive()).ShouldBeNull();
    }

    [Fact]
    public async Task End_WithoutAWorkout_ReturnsNull()
    {
        // Arrange
        var health = CreateHealth(new FakeHealthBackend());

        // Act
        var workout = await health.Activity.End();

        // Assert
        workout.ShouldBeNull();
    }

    [Fact]
    public async Task RequestPermissions_ReportsTheDeniedOnes()
    {
        // Arrange
        var health = CreateHealth(new FakeHealthBackend { Denied = ["android.permission.BODY_SENSORS"] });

        // Act
        var result = await health.RequestPermissions([new HealthPermissionDto { HealthDataType = HealthDataType.HeartRate, PermissionType = PermissionType.Read }], TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.DeniedPermissions.ShouldBe(["android.permission.BODY_SENSORS"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RequestPermissions_ForATypeTheWatchDoesntOffer_Throws(bool hasSensors)
    {
        // Arrange
        var backend = new FakeHealthBackend();
        var health = CreateHealth(hasSensors ? backend : new UnavailableHealthBackend());
        HealthPermissionDto[] permissions =
        [
            new() { HealthDataType = HealthDataType.HeartRate, PermissionType = PermissionType.Read },
            new() { HealthDataType = HealthDataType.Steps, PermissionType = PermissionType.Read },
        ];

        // Act
        var request = () => health.RequestPermissions(permissions, TestContext.Current.CancellationToken);

        // Assert
        var exception = await request.ShouldThrowAsync<HealthDataTypeNotSupportedException>();
        exception.DataTypes.ShouldBe([HealthDataType.Steps]);
        exception.Platform.ShouldBe(hasSensors ? "Wear OS" : "the desktop preview");
        exception.Message.ShouldContain("Steps");
        backend.PermissionRequests.ShouldBe(0);
    }

    [Fact]
    public async Task RequestPermissions_WithoutHealthSensors_ReportsTheSdkUnavailable()
    {
        // Arrange
        var health = CreateHealth(new UnavailableHealthBackend());

        // Act
        var result = await health.RequestPermissions([new HealthPermissionDto { HealthDataType = HealthDataType.HeartRate, PermissionType = PermissionType.Read }], TestContext.Current.CancellationToken);

        // Assert
        health.IsSupported.ShouldBeFalse();
        result.Error.ShouldBe(RequestPermissionError.SdkUnavailable);
    }

    [Fact]
    public async Task Dispose_ClearsTheHeartRateCallback()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        var health = CreateHealth(backend);
        await health.Activity.Start(ActivityType.Yoga);

        // Act
        health.Dispose();

        // Assert
        backend.HeartRateReceived.ShouldBeNull();
    }

    [Fact]
    public async Task Workout_EndedByThePlatform_EndsTheSession()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        var health = CreateHealth(backend);
        await health.Activity.Start(ActivityType.Running);

        // Act
        backend.EndFromThePlatform();

        // Assert
        var isRunning = await health.Activity.IsRunning();
        isRunning.ShouldBeFalse();
        var workout = await health.Activity.End();
        workout.ShouldBeNull();
        await health.Activity.Start(ActivityType.Walking);
        backend.Calls.ShouldBe(["start Running", "start Walking"]);
    }

    [Fact]
    public async Task Dispose_WithoutAStore_EndsARunningWorkout()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        var health = CreateHealth(backend);
        await health.Activity.Start(ActivityType.Yoga);

        // Act
        health.Dispose();

        // Assert
        backend.Calls.ShouldBe(["start Yoga", "end"]);
        backend.WorkoutEnded.ShouldBeNull();
    }

    [Fact]
    public async Task Dispose_WithAStore_LeavesTheWorkoutRunning()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        var store = new MemoryWorkoutStore();
        var health = CreateHealth(backend, store);
        await health.Activity.Start(ActivityType.Running, "Evening run");
        backend.SendHeartRate(150);

        // Act
        health.Dispose();

        // Assert
        backend.Calls.ShouldBe(["start Running", "detach"]);
        store.Saved.ShouldNotBeNull();
        store.Saved.Title.ShouldBe("Evening run");
        store.Saved.HeartRateCount.ShouldBe(1);
    }

    [Fact]
    public async Task NewService_WhenThePlatformStillRunsTheWorkout_PicksItUp()
    {
        // Arrange
        var start = DateTimeOffset.UtcNow.AddMinutes(-20);
        var store = new MemoryWorkoutStore
        {
            Saved = new SavedWorkout(
                "workout-1",
                ActivityType.Running,
                "Evening run",
                start,
                WorkoutSessionState.Paused,
                [new SavedPause(start.AddMinutes(10), null)],
                HeartRateCount: 2,
                HeartRateSum: 300,
                MaxHeartRate: 160,
                MinHeartRate: 140),
        };
        var backend = new FakeHealthBackend { IsStillRunning = true };

        // Act
        var health = CreateHealth(backend, store);
        var active = await health.Activity.GetActive();
        await health.Activity.Resume();
        backend.SendHeartRate(180);
        var workout = await health.Activity.End();

        // Assert
        active.ShouldNotBeNull();
        active.Id.ShouldBe("workout-1");
        active.Title.ShouldBe("Evening run");
        backend.Calls.ShouldBe(["recover", "resume", "end"]);
        workout.ShouldNotBeNull();
        workout.AverageHeartRate.ShouldBe(160);
        workout.MaxHeartRate.ShouldBe(180);
        store.Saved.ShouldBeNull();
    }

    [Fact]
    public async Task NewService_WhenTheWorkoutEndedMeanwhile_ForgetsIt()
    {
        // Arrange
        var store = new MemoryWorkoutStore
        {
            Saved = new SavedWorkout("workout-1", ActivityType.Running, null, DateTimeOffset.UtcNow, WorkoutSessionState.Running, [], 0, 0, null, null),
        };
        var backend = new FakeHealthBackend { IsStillRunning = false };

        // Act
        var health = CreateHealth(backend, store);
        var active = await health.Activity.GetActive();

        // Assert
        active.ShouldBeNull();
        store.Saved.ShouldBeNull();
        backend.HeartRateReceived.ShouldBeNull();
    }

    [Fact]
    public async Task Workout_EndedByThePlatform_ClearsTheStore()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        var store = new MemoryWorkoutStore();
        var health = CreateHealth(backend, store);
        await health.Activity.Start(ActivityType.Running);

        // Act
        backend.EndFromThePlatform();

        // Assert
        store.Saved.ShouldBeNull();
    }

    [Fact]
    public async Task Workout_IsSavedEvery30SecondsUntilItEnds()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        var store = new MemoryWorkoutStore();
        var clock = new ManualClock();
        var health = CreateHealth(backend, store, clock);
        await health.Activity.Start(ActivityType.Running);

        // Act
        clock.Advance(TimeSpan.FromSeconds(10));
        backend.SendHeartRate(120);
        var countAfter10Seconds = store.Saved!.HeartRateCount;
        clock.Advance(TimeSpan.FromSeconds(21));
        var saved = store.Saved;
        await health.Activity.End();
        clock.Advance(TimeSpan.FromSeconds(60));

        // Assert
        countAfter10Seconds.ShouldBe(0);
        saved.HeartRateCount.ShouldBe(1);
        saved.HeartRateSum.ShouldBe(120);
        saved.SavedAt.ShouldBe(clock.Start + TimeSpan.FromSeconds(31));
        store.Saved.ShouldBeNull();
    }

    [Fact]
    public async Task Dispose_WhileARecoveryRuns_DetachesAfterIt()
    {
        // Arrange
        var store = new MemoryWorkoutStore
        {
            Saved = new SavedWorkout("workout-1", ActivityType.Running, null, DateTimeOffset.UtcNow, WorkoutSessionState.Running, [], 0, 0, null, null),
        };
        var recovery = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var backend = new FakeHealthBackend { Recovery = recovery };
        var health = CreateHealth(backend, store);

        // Act
        health.Dispose();
        var callsWhileRecovering = backend.Calls.ToList();
        recovery.SetResult(true);
        await backend.Detached.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Assert
        callsWhileRecovering.ShouldBe(["recover"]);
        backend.Calls.ShouldBe(["recover", "detach"]);
        backend.HeartRateReceived.ShouldBeNull();
        store.Saved.ShouldNotBeNull();
    }

    [Fact]
    public void FileWorkoutStore_KeepsAWorkoutAcrossInstances()
    {
        // Arrange
        var folder = Path.Combine(Path.GetTempPath(), "watchious-tests-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(folder, "workout.json");
        var start = new DateTimeOffset(2026, 11, 24, 18, 0, 0, TimeSpan.FromHours(1));
        var workout = new SavedWorkout("workout-1", ActivityType.Running, "Evening run", start, WorkoutSessionState.Paused,
            [new SavedPause(start.AddMinutes(10), null)], 2, 300, 160, 140);
        try
        {
            // Act
            new FileWorkoutStore(path).Save(workout);
            var loaded = new FileWorkoutStore(path).Load();

            // Assert
            loaded.ShouldNotBeNull();
            loaded.ShouldBe(workout with { Pauses = loaded.Pauses });
            loaded.Pauses.ShouldBe([new SavedPause(start.AddMinutes(10), null)]);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void FileWorkoutStore_WithACorruptFile_LoadsNoWorkout()
    {
        // Arrange
        var folder = Path.Combine(Path.GetTempPath(), "watchious-tests-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(folder, "workout.json");
        Directory.CreateDirectory(folder);
        File.WriteAllText(path, "{\"Id\":\"workout-1\",\"Activity");
        try
        {
            // Act
            var loaded = new FileWorkoutStore(path).Load();

            // Assert
            loaded.ShouldBeNull();
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static HealthService CreateHealth(
        IHealthBackend backend,
        IWorkoutStore? store = null,
        TimeProvider? clock = null,
        EndedWorkouts? endedWorkouts = null,
        WatchEvents? events = null)
    {
        events ??= TestWatchEvents.Unguarded;
        return new HealthService(
            backend,
            events,
            endedWorkouts ?? new EndedWorkouts(new ServiceCollection().BuildServiceProvider(), events),
            store,
            clock);
    }

    private sealed class ManualClock : TimeProvider
    {
        private readonly List<ManualTimer> _timers = [];
        private DateTimeOffset _now = new(2026, 11, 24, 18, 0, 0, TimeSpan.Zero);

        public ManualClock()
        {
            Start = _now;
        }

        public DateTimeOffset Start { get; }

        public override DateTimeOffset GetUtcNow()
        {
            return _now;
        }

        public void Advance(TimeSpan time)
        {
            _now += time;
            foreach (var timer in _timers.Where(timer => _now >= timer.Due).ToList())
            {
                timer.Due = _now + timer.Period;
                timer.Callback();
            }
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(_timers) { Callback = () => callback(state), Due = _now + dueTime, Period = period };
            _timers.Add(timer);
            return timer;
        }

        private sealed class ManualTimer(List<ManualTimer> timers) : ITimer
        {
            public required Action Callback { get; init; }

            public DateTimeOffset Due { get; set; }

            public TimeSpan Period { get; init; }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                throw new NotSupportedException();
            }

            public void Dispose()
            {
                timers.Remove(this);
            }

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }
}
