using Kebechet.Types.Health.Enums;
using Shouldly;
using Watchious.Health;
using Xunit;

namespace Watchious.Core.Tests;

public class WorkoutMetricsTests
{
    [Fact]
    public async Task MetricsReceived_HasEverythingMeasuredSoFar()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        using var health = HealthTests.CreateHealth(backend);
        var received = new List<WorkoutMetrics>();
        void OnMetrics(object? sender, WorkoutMetrics metrics) => received.Add(metrics);
        health.Activity.MetricsReceived += OnMetrics;
        await health.Activity.Start(ActivityType.Running);

        // Act
        backend.SendHeartRate(120);
        backend.SendMetrics((WorkoutMetric.EnergyBurned, 3.5));
        backend.SendHeartRate(125);
        backend.SendMetrics();
        var metrics = await health.Activity.GetMetrics();
        health.Activity.MetricsReceived -= OnMetrics;

        // Assert
        received.ShouldBe(
        [
            new WorkoutMetrics { HeartRate = 120, EnergyBurned = 3.5 },
            new WorkoutMetrics { HeartRate = 125, EnergyBurned = 3.5 },
        ]);
        metrics.ShouldBe(received[^1]);
    }

    [Fact]
    public async Task End_HasTheTotals()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        using var health = HealthTests.CreateHealth(backend);
        await health.Activity.Start(ActivityType.Running);
        backend.SendMetrics((WorkoutMetric.EnergyBurned, 10));
        backend.SendMetrics((WorkoutMetric.EnergyBurned, 42.5), (WorkoutMetric.Distance, 1200));

        // Act
        var workout = await health.Activity.End();

        // Assert
        workout!.EnergyBurned.ShouldBe(42.5);
        workout.Distance.ShouldBe(1200);
        var metrics = await health.Activity.GetMetrics();
        metrics.ShouldBeNull();
        backend.MetricsReceived.ShouldBeNull();
    }

    [Fact]
    public async Task End_WithoutMeasuredTotals_HasNone()
    {
        // Arrange
        using var health = HealthTests.CreateHealth(new FakeHealthBackend());
        await health.Activity.Start(ActivityType.Running);

        // Act
        var workout = await health.Activity.End();

        // Assert
        workout!.EnergyBurned.ShouldBeNull();
        workout.Distance.ShouldBeNull();
    }

    [Fact]
    public async Task Start_ForgetsTheMetricsOfTheWorkoutBefore()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        using var health = HealthTests.CreateHealth(backend);
        await health.Activity.Start(ActivityType.Running);
        backend.SendHeartRate(150);
        backend.SendMetrics((WorkoutMetric.EnergyBurned, 42.5));
        await health.Activity.End();

        // Act
        await health.Activity.Start(ActivityType.Walking);

        // Assert
        var metrics = await health.Activity.GetMetrics();
        metrics.ShouldBe(new WorkoutMetrics());
    }

    [Fact]
    public async Task ARestartedApp_KnowsTheTotalsUntilTheWatchTellsMore()
    {
        // Arrange
        var store = new MemoryWorkoutStore();
        var backend = new FakeHealthBackend();
        var first = HealthTests.CreateHealth(backend, store);
        await first.Activity.Start(ActivityType.Running);
        backend.SendMetrics((WorkoutMetric.EnergyBurned, 42.5), (WorkoutMetric.Distance, 1200), (WorkoutMetric.Speed, 3));
        first.Dispose();

        // Act
        using var second = HealthTests.CreateHealth(new FakeHealthBackend { IsStillRunning = true }, store);
        var metrics = await second.Activity.GetMetrics();

        // Assert
        metrics.ShouldBe(new WorkoutMetrics { EnergyBurned = 42.5, Distance = 1200 });
    }

    [Fact]
    public async Task Speed_ComesFromTheDistance_WhenTheWatchDoesntTellIt()
    {
        // Arrange
        var clock = new ManualClock();
        var backend = new FakeHealthBackend();
        using var health = HealthTests.CreateHealth(backend, clock: clock);
        await health.Activity.Start(ActivityType.Walking);
        var speeds = new List<double?>();

        // Act: 1.5 meters per second for 40 seconds, then standing still.
        for (var second = 0; second <= 80; second += 4)
        {
            backend.SendMetrics((WorkoutMetric.Distance, Math.Min(second, 40) * 1.5));
            var metrics = await health.Activity.GetMetrics();
            speeds.Add(metrics!.Speed);
            clock.Advance(TimeSpan.FromSeconds(4));
        }

        // Assert
        speeds[..2].ShouldBe([null, null]);
        speeds[2..11].ShouldAllBe(speed => speed == 1.5);
        speeds[^1].ShouldBe(0);
    }

    [Fact]
    public async Task Speed_OfTheWatch_GoesFirst()
    {
        // Arrange
        var clock = new ManualClock();
        var backend = new FakeHealthBackend();
        using var health = HealthTests.CreateHealth(backend, clock: clock);
        await health.Activity.Start(ActivityType.Running);

        // Act
        backend.SendMetrics((WorkoutMetric.Distance, 0), (WorkoutMetric.Speed, 3.2));
        clock.Advance(TimeSpan.FromSeconds(10));
        backend.SendMetrics((WorkoutMetric.Distance, 20));
        var metrics = await health.Activity.GetMetrics();

        // Assert
        metrics!.Speed.ShouldBe(3.2);
    }

    [Fact]
    public async Task Speed_IsUnknownWhilePaused_AndStartsAfresh()
    {
        // Arrange
        var clock = new ManualClock();
        var backend = new FakeHealthBackend();
        using var health = HealthTests.CreateHealth(backend, clock: clock);
        await health.Activity.Start(ActivityType.Walking);
        backend.SendMetrics((WorkoutMetric.Distance, 0));
        clock.Advance(TimeSpan.FromSeconds(10));
        backend.SendMetrics((WorkoutMetric.Distance, 15));

        // Act
        await health.Activity.Pause();
        backend.SendMetrics((WorkoutMetric.Distance, 15));
        var paused = await health.Activity.GetMetrics();
        clock.Advance(TimeSpan.FromMinutes(5));
        await health.Activity.Resume();
        backend.SendMetrics((WorkoutMetric.Distance, 15));
        clock.Advance(TimeSpan.FromSeconds(10));
        backend.SendMetrics((WorkoutMetric.Distance, 35));
        var resumed = await health.Activity.GetMetrics();

        // Assert
        paused.ShouldBe(new WorkoutMetrics { Distance = 15 });
        resumed!.Speed.ShouldBe(2);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(0.0, null)]
    [InlineData(4.0, 250)]
    public void PacePerKilometer_IsTheTimeForAKilometer(double? speed, int? seconds)
    {
        // Act
        var metrics = new WorkoutMetrics { Speed = speed };

        // Assert
        metrics.PacePerKilometer.ShouldBe(seconds is null ? null : TimeSpan.FromSeconds(seconds.Value));
    }
}
