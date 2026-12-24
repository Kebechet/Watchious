using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Extensions;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;
using Shouldly;
using Watchious.Health;
using Xunit;

namespace Watchious.Core.Tests;

public class WorkoutToPhoneTests
{
    private readonly FakeHealthBackend _backend = new();
    private readonly MemoryWorkoutStore _store = new();

    [Fact]
    public async Task MirroredWorkout_SendsWhatIsMeasuredToThePhone()
    {
        // Arrange
        var health = HealthTests.CreateHealth(_backend);
        await health.Activity.Start(ActivityType.Running, "Lunch run", new WorkoutOptions { MirrorToPhone = true });
        var session = await health.Activity.GetActive();

        // Act
        _backend.SendHeartRate(121);
        _backend.SendMetrics((WorkoutMetric.EnergyBurned, 12.5), (WorkoutMetric.Distance, 250), (WorkoutMetric.Speed, 2.5));

        // Assert
        var json = Encoding.UTF8.GetString(_backend.SentToPhone.ShouldHaveSingleItem());
        json.ShouldBe($$"""{"workoutId":"{{session!.Id}}","title":"Lunch run","heartRate":121,"energyBurned":12.5,"distance":250,"speed":2.5}""");
    }

    [Fact]
    public async Task MirroredWorkout_LeavesOutWhatIsNotMeasured()
    {
        // Arrange
        var health = HealthTests.CreateHealth(_backend);
        await health.Activity.Start(ActivityType.Yoga, options: new WorkoutOptions { MirrorToPhone = true });
        var session = await health.Activity.GetActive();

        // Act
        _backend.SendMetrics((WorkoutMetric.EnergyBurned, 3));

        // Assert
        var json = Encoding.UTF8.GetString(_backend.SentToPhone.ShouldHaveSingleItem());
        json.ShouldBe($$"""{"workoutId":"{{session!.Id}}","energyBurned":3}""");
    }

    [Fact]
    public async Task WorkoutWithoutMirroring_SendsNothing()
    {
        // Arrange
        var health = HealthTests.CreateHealth(_backend);
        await health.Activity.Start(ActivityType.Running);

        // Act
        _backend.SendMetrics((WorkoutMetric.EnergyBurned, 3));

        // Assert
        _backend.SentToPhone.ShouldBeEmpty();
    }

    [Fact]
    public async Task MirroredWorkout_IsMirroredAfterARestartToo()
    {
        // Arrange
        var first = HealthTests.CreateHealth(new FakeHealthBackend(), _store);
        await first.Activity.Start(ActivityType.Running, options: new WorkoutOptions { MirrorToPhone = true });
        var backend = new FakeHealthBackend { IsStillRunning = true };
        var second = HealthTests.CreateHealth(backend, _store);
        await second.Activity.GetActive();

        // Act
        backend.SendMetrics((WorkoutMetric.EnergyBurned, 3));

        // Assert
        backend.Calls.ShouldContain("recover with the phone");
        backend.SentToPhone.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task FinishedWorkout_ArrivesWithItsIdAndPauses()
    {
        // Arrange
        var health = HealthTests.CreateHealth(_backend);
        await health.Activity.Start(ActivityType.Running, "Lunch run");
        await health.Activity.Pause();
        await health.Activity.Resume();
        var workout = await health.Activity.End();

        // Act
        var json = JsonSerializer.Serialize(workout!, WorkoutJson.TypeInfo);

        // Assert
        var received = JsonSerializer.Deserialize<WorkoutDto>(json);
        received!.Id.ShouldBe(workout!.Id);
        received.ActivityType.ShouldBe(ActivityType.Running);
        received.Title.ShouldBe("Lunch run");
        received.EndTime.ShouldBe(workout.EndTime);
        received.Metadata!["PauseCount"].ToString().ShouldBe("1");
    }

    [Fact]
    public async Task FinishedWorkout_NeedsMoreThanAContextWithTheWorkoutDto()
    {
        // Arrange
        var health = HealthTests.CreateHealth(_backend);
        await health.Activity.Start(ActivityType.Running);
        var workout = await health.Activity.End();

        // Act
        var serialize = () => JsonSerializer.Serialize(workout!, OnlyWorkoutJsonContext.Default.WorkoutDto);

        // Assert
        serialize.ShouldThrow<NotSupportedException>();
    }
}

[JsonSerializable(typeof(WorkoutDto))]
internal sealed partial class OnlyWorkoutJsonContext : JsonSerializerContext;
