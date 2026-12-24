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
    public async Task End_HasTheEnergyBurned()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        using var health = HealthTests.CreateHealth(backend);
        await health.Activity.Start(ActivityType.Running);
        backend.SendMetrics((WorkoutMetric.EnergyBurned, 10));
        backend.SendMetrics((WorkoutMetric.EnergyBurned, 42.5));

        // Act
        var workout = await health.Activity.End();

        // Assert
        workout!.EnergyBurned.ShouldBe(42.5);
        var metrics = await health.Activity.GetMetrics();
        metrics.ShouldBeNull();
        backend.MetricsReceived.ShouldBeNull();
    }

    [Fact]
    public async Task End_WithoutAMeasuredEnergy_HasNone()
    {
        // Arrange
        using var health = HealthTests.CreateHealth(new FakeHealthBackend());
        await health.Activity.Start(ActivityType.Running);

        // Act
        var workout = await health.Activity.End();

        // Assert
        workout!.EnergyBurned.ShouldBeNull();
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
    public async Task ARestartedApp_KnowsTheEnergyBurnedUntilTheWatchTellsMore()
    {
        // Arrange
        var store = new MemoryWorkoutStore();
        var backend = new FakeHealthBackend();
        var first = HealthTests.CreateHealth(backend, store);
        await first.Activity.Start(ActivityType.Running);
        backend.SendMetrics((WorkoutMetric.EnergyBurned, 42.5));
        first.Dispose();

        // Act
        using var second = HealthTests.CreateHealth(new FakeHealthBackend { IsStillRunning = true }, store);
        var metrics = await second.Activity.GetMetrics();

        // Assert
        metrics.ShouldBe(new WorkoutMetrics { EnergyBurned = 42.5 });
    }
}
