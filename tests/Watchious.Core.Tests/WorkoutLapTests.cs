using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Shouldly;
using Watchious.Health;
using Xunit;

namespace Watchious.Core.Tests;

public class WorkoutLapTests
{
    private readonly ManualClock _clock = new();
    private readonly FakeHealthBackend _backend = new() { IsStillRunning = true };

    [Fact]
    public async Task MarkLap_HasWhatWasMeasuredSinceTheLastOne()
    {
        // Arrange
        using var health = CreateHealth();
        var ended = new List<WorkoutLap>();
        void OnLapEnded(object? sender, WorkoutLap lap) => ended.Add(lap);
        health.Activity.LapEnded += OnLapEnded;
        await health.Activity.Start(ActivityType.Running);
        var start = _clock.GetUtcNow();

        // Act
        Run(seconds: 60, distance: 200, energy: 10, heartRate: 120);
        var first = await health.Activity.MarkLap();
        Run(seconds: 30, distance: 350, energy: 16, heartRate: 150);
        Run(seconds: 30, distance: 500, energy: 25, heartRate: 170);
        var second = await health.Activity.MarkLap();
        var laps = await health.Activity.GetLaps();
        health.Activity.LapEnded -= OnLapEnded;

        // Assert
        first.ShouldBe(new WorkoutLap
        {
            Number = 1, StartTime = start, EndTime = start.AddSeconds(60), ActiveDuration = TimeSpan.FromSeconds(60),
            Distance = 200, EnergyBurned = 10, AverageHeartRate = 120, MaxHeartRate = 120, MinHeartRate = 120,
        });
        second.ShouldBe(new WorkoutLap
        {
            Number = 2, StartTime = start.AddSeconds(60), EndTime = start.AddSeconds(120), ActiveDuration = TimeSpan.FromSeconds(60),
            Distance = 300, EnergyBurned = 15, AverageHeartRate = 160, MaxHeartRate = 170, MinHeartRate = 150,
        });
        laps.ShouldBe([first, second]);
        ended.ShouldBe([first, second]);
        _backend.Calls.ShouldBe(["start Running", "lap", "lap"]);
    }

    [Fact]
    public async Task MarkLap_TakesWhatTheWatchItselfMeasured()
    {
        // Arrange
        using var health = CreateHealth();
        await health.Activity.Start(ActivityType.Running);
        Run(seconds: 60, distance: 200, energy: 10, heartRate: 120);
        var end = _clock.GetUtcNow().AddMilliseconds(-300);
        _backend.LapSummary = new LapSummary(end, Distance: 212, EnergyBurned: null, AverageHeartRate: 125, MaxHeartRate: 131, MinHeartRate: 118);

        // Act
        var lap = await health.Activity.MarkLap();

        // Assert
        lap.EndTime.ShouldBe(end);
        lap.Distance.ShouldBe(212);
        lap.EnergyBurned.ShouldBe(10);
        lap.AverageHeartRate.ShouldBe(125);
        lap.MaxHeartRate.ShouldBe(131);
        lap.MinHeartRate.ShouldBe(118);
    }

    [Fact]
    public async Task ALap_DoesNotCountThePauses()
    {
        // Arrange
        using var health = CreateHealth();
        await health.Activity.Start(ActivityType.Running);

        // Act
        _clock.Advance(TimeSpan.FromSeconds(20));
        _backend.ReportState(WorkoutSessionState.Paused, _clock.GetUtcNow());
        _clock.Advance(TimeSpan.FromSeconds(10));
        var first = await health.Activity.MarkLap();
        _clock.Advance(TimeSpan.FromSeconds(5));
        _backend.ReportState(WorkoutSessionState.Running, _clock.GetUtcNow());
        _clock.Advance(TimeSpan.FromSeconds(40));
        var second = await health.Activity.MarkLap();

        // Assert
        first.ActiveDuration.ShouldBe(TimeSpan.FromSeconds(20));
        second.ActiveDuration.ShouldBe(TimeSpan.FromSeconds(40));
        (second.EndTime - second.StartTime).ShouldBe(TimeSpan.FromSeconds(45));
        second.Distance.ShouldBeNull();
        second.AverageHeartRate.ShouldBeNull();
    }

    // With the screen off a Wear OS watch hands over the heart rates of a minute at once.
    [Fact]
    public async Task AHeartRateFromBeforeTheLap_BelongsToTheWorkoutOnly()
    {
        // Arrange
        using var health = CreateHealth();
        await health.Activity.Start(ActivityType.Running);
        _clock.Advance(TimeSpan.FromSeconds(60));
        await health.Activity.MarkLap();

        // Act
        _backend.SendHeartRate(180, _clock.GetUtcNow().AddSeconds(-5));
        _clock.Advance(TimeSpan.FromSeconds(10));
        _backend.SendHeartRate(140, _clock.GetUtcNow());
        var lap = await health.Activity.MarkLap();
        var workout = await health.Activity.End();

        // Assert
        lap.MaxHeartRate.ShouldBe(140);
        workout!.MaxHeartRate.ShouldBe(180);
    }

    [Fact]
    public async Task WorkoutEnded_HasTheRestAsTheLastLap()
    {
        // Arrange
        using var health = CreateHealth();
        var ended = new TaskCompletionSource<WorkoutEndedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnEnded(object? sender, WorkoutEndedEventArgs args) => ended.TrySetResult(args);
        health.Activity.WorkoutEnded += OnEnded;
        await health.Activity.Start(ActivityType.Running);
        Run(seconds: 60, distance: 200, energy: 10, heartRate: 120);
        await health.Activity.MarkLap();
        Run(seconds: 15, distance: 260, energy: 13, heartRate: 140);

        // Act
        await health.Activity.End();
        var args = await ended.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        var lapsAfterwards = await health.Activity.GetLaps();
        health.Activity.WorkoutEnded -= OnEnded;

        // Assert
        args.Laps.Select(lap => lap.Distance).ShouldBe([200, 60]);
        args.Laps[1].Number.ShouldBe(2);
        args.Laps[1].ActiveDuration.ShouldBe(TimeSpan.FromSeconds(15));
        args.Laps[1].AverageHeartRate.ShouldBe(140);
        lapsAfterwards.ShouldBeEmpty();
    }

    // The watch's own time of the end can be a little earlier than the app's of the lap.
    [Fact]
    public async Task ALap_NeverEndsBeforeItStarts()
    {
        // Arrange
        using var health = CreateHealth();
        var ended = new TaskCompletionSource<WorkoutEndedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnEnded(object? sender, WorkoutEndedEventArgs args) => ended.TrySetResult(args);
        health.Activity.WorkoutEnded += OnEnded;
        await health.Activity.Start(ActivityType.Running);
        _clock.Advance(TimeSpan.FromSeconds(10));
        var lap = await health.Activity.MarkLap();

        // Act
        _backend.EndFromThePlatform(WorkoutEndReason.OtherApp, lap.EndTime.AddMilliseconds(-20));
        var args = await ended.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        health.Activity.WorkoutEnded -= OnEnded;

        // Assert
        args.Laps.Count.ShouldBe(2);
        args.Laps[1].EndTime.ShouldBe(lap.EndTime);
        args.Laps[1].ActiveDuration.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public async Task WorkoutEnded_WithoutALap_HasNone()
    {
        // Arrange
        using var health = CreateHealth();
        var ended = new TaskCompletionSource<WorkoutEndedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnEnded(object? sender, WorkoutEndedEventArgs args) => ended.TrySetResult(args);
        health.Activity.WorkoutEnded += OnEnded;
        await health.Activity.Start(ActivityType.Running);

        // Act
        await health.Activity.End();
        var args = await ended.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        health.Activity.WorkoutEnded -= OnEnded;

        // Assert
        args.Laps.ShouldBeEmpty();
    }

    [Fact]
    public async Task Laps_OutliveTheApp()
    {
        // Arrange
        var path = Path.Combine(Path.GetTempPath(), "watchious-tests", $"{Guid.NewGuid()}.json");
        using (var health = CreateHealth(new FileWorkoutStore(path)))
        {
            await health.Activity.Start(ActivityType.Running);
            Run(seconds: 60, distance: 200, energy: 10, heartRate: 120);
            await health.Activity.MarkLap();
            Run(seconds: 20, distance: 280, energy: 14, heartRate: 150);
        }

        // Act
        using var restarted = CreateHealth(new FileWorkoutStore(path));
        var laps = await restarted.Activity.GetLaps();
        var next = await restarted.Activity.MarkLap();

        // Assert
        laps.ShouldHaveSingleItem().Distance.ShouldBe(200);
        next.Number.ShouldBe(2);
        next.Distance.ShouldBe(80);
        next.AverageHeartRate.ShouldBe(150);
        next.ActiveDuration.ShouldBe(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task MarkLap_WhenTheWatchDoesNotAnswer_HasWhatThePackageMeasured()
    {
        // Arrange
        using var health = CreateHealth();
        await health.Activity.Start(ActivityType.Running);
        Run(seconds: 60, distance: 200, energy: 10, heartRate: 120);
        _backend.LapAnswer = new TaskCompletionSource<LapSummary?>().Task;

        var press = _clock.GetUtcNow();

        // Act
        var marking = health.Activity.MarkLap();
        _clock.Advance(health.StateChangeTime);
        var lap = await marking;

        // Assert
        lap.Distance.ShouldBe(200);
        lap.EndTime.ShouldBe(press);
    }

    [Fact]
    public async Task MarkLap_WhenTheWorkoutEndsMeanwhile_Throws()
    {
        // Arrange
        using var health = CreateHealth();
        var answer = new TaskCompletionSource<LapSummary?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _backend.LapAnswer = answer.Task;
        await health.Activity.Start(ActivityType.Running);

        // Act
        var marking = health.Activity.MarkLap();
        _backend.EndFromThePlatform(WorkoutEndReason.OtherApp, _clock.GetUtcNow());
        answer.SetResult(null);

        // Assert
        await Should.ThrowAsync<InvalidOperationException>(() => marking);
    }

    [Fact]
    public async Task MarkLap_WithoutAWorkout_Throws()
    {
        // Arrange
        using var health = CreateHealth();

        // Act & Assert
        await Should.ThrowAsync<InvalidOperationException>(() => health.Activity.MarkLap());
        _backend.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task GoalReached_ComesOnceForEach()
    {
        // Arrange
        using var health = CreateHealth();
        var reached = new List<(WorkoutGoalKind Kind, double Value)>();
        void OnGoalReached(object? sender, WorkoutGoalReached goal) => reached.Add((goal.Goal.Kind, goal.Value));
        health.Activity.GoalReached += OnGoalReached;
        var options = new WorkoutOptions
        {
            Goals = [WorkoutGoal.Distance(1000, isRepeated: true), WorkoutGoal.Distance(1500), WorkoutGoal.EnergyBurned(100)],
        };

        // Act
        await health.Activity.Start(ActivityType.Running, options: options);
        Run(seconds: 1, distance: 999, energy: 50, heartRate: 120);
        Run(seconds: 1, distance: 1000, energy: 100, heartRate: 120);
        Run(seconds: 1, distance: 1600, energy: 101, heartRate: 120);
        Run(seconds: 1, distance: 3100, energy: 250, heartRate: 120);
        health.Activity.GoalReached -= OnGoalReached;

        // Assert
        reached.ShouldBe(
        [
            (WorkoutGoalKind.Distance, 1000), (WorkoutGoalKind.EnergyBurned, 100), (WorkoutGoalKind.Distance, 1500), (WorkoutGoalKind.Distance, 3000),
        ]);
    }

    [Fact]
    public async Task AGoalInTime_NeedsNoMeasurementAndDoesNotCountThePauses()
    {
        // Arrange
        using var health = CreateHealth();
        var start = _clock.GetUtcNow();
        var reached = new List<(double Value, double Seconds)>();
        void OnGoalReached(object? sender, WorkoutGoalReached goal) => reached.Add((goal.Value, (_clock.GetUtcNow() - start).TotalSeconds));
        health.Activity.GoalReached += OnGoalReached;
        var options = new WorkoutOptions { Goals = [WorkoutGoal.Time(TimeSpan.FromSeconds(30), isRepeated: true), WorkoutGoal.Time(TimeSpan.FromSeconds(45))] };

        // Act
        await health.Activity.Start(ActivityType.Running, options: options);
        Advance(35);
        _backend.ReportState(WorkoutSessionState.Paused, _clock.GetUtcNow());
        Advance(100);
        _backend.ReportState(WorkoutSessionState.Running, _clock.GetUtcNow());
        Advance(30);
        await health.Activity.End();
        Advance(100);
        health.Activity.GoalReached -= OnGoalReached;

        // Assert
        reached.ShouldBe([(30, 30), (45, 145), (60, 160)]);
    }

    [Fact]
    public async Task AReachedGoal_DoesNotComeAgainAfterACrashOfTheApp()
    {
        // Arrange
        var store = new MemoryWorkoutStore();
        var options = new WorkoutOptions { Goals = [WorkoutGoal.Distance(1000), WorkoutGoal.Distance(2000)] };
        // Not disposed before the next one begins, as in a crash.
        using var crashed = CreateHealth(store);
        await crashed.Activity.Start(ActivityType.Running, options: options);
        Run(seconds: 1, distance: 1200, energy: 50, heartRate: 120);
        using var restarted = CreateHealth(store);
        var reached = new List<double>();
        void OnGoalReached(object? sender, WorkoutGoalReached goal) => reached.Add(goal.Value);
        restarted.Activity.GoalReached += OnGoalReached;
        await restarted.Activity.GetActive();

        // Act
        Run(seconds: 1, distance: 1300, energy: 50, heartRate: 120);
        Run(seconds: 1, distance: 2000, energy: 50, heartRate: 120);
        restarted.Activity.GoalReached -= OnGoalReached;

        // Assert
        reached.ShouldBe([2000]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void AGoal_IsMoreThanZero(double value)
    {
        // Act & Assert
        Should.Throw<ArgumentOutOfRangeException>(() => WorkoutGoal.Distance(value));
    }

    private HealthService CreateHealth(IWorkoutStore? store = null)
    {
        return HealthTests.CreateHealth(_backend, store, _clock);
    }

    // The watch's totals since the start of the workout, after that many seconds.
    private void Run(int seconds, double distance, double energy, double heartRate)
    {
        _clock.Advance(TimeSpan.FromSeconds(seconds));
        _backend.SendHeartRate(heartRate, _clock.GetUtcNow());
        _backend.SendMetrics((WorkoutMetric.Distance, distance), (WorkoutMetric.EnergyBurned, energy));
    }

    private void Advance(int seconds)
    {
        for (var i = 0; i < seconds; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
        }
    }
}
