using System.Text.Json;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Enums.Errors;
using Kebechet.Types.Health.Models.Metrics.Write;
using Shouldly;
using Watchious.Essentials;
using Watchious.Health;
using Xunit;

namespace Watchious.Core.Tests;

// The sports and heart rate zones of a workout, which only an Apple Watch has (IAppleWorkoutService).
public class AppleWorkoutTests
{
    private readonly FakeAppleWorkouts _watch = new();
    private readonly ManualClock _clock = new();

    [Fact]
    public async Task WearOS_ThrowsForAll()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        using var health = HealthTests.CreateHealth(backend);
        using var workouts = new AppleWorkoutService(health, backend, TestWatchEvents.Unguarded);

        // Act & Assert
        workouts.IsSupported.ShouldBeFalse();
        var exception = await Should.ThrowAsync<FeatureNotSupportedException>(() => workouts.BeginActivity(ActivityType.Running));
        exception.Message.ShouldContain("Wear OS");
        await Should.ThrowAsync<FeatureNotSupportedException>(() => workouts.GetDetails());
        await Should.ThrowAsync<FeatureNotSupportedException>(() => workouts.GetDetails("workout-1"));
        await Should.ThrowAsync<FeatureNotSupportedException>(() => workouts.GetHeartRateZones());
    }

    [Fact]
    public async Task BeginActivity_TellsTheWatchTheSport()
    {
        // Arrange
        var backend = new FakeHealthBackend { AppleWorkouts = _watch };
        using var health = HealthTests.CreateHealth(backend);
        using var workouts = new AppleWorkoutService(health, backend, TestWatchEvents.Unguarded);
        await health.Activity.Start(ActivityType.SwimBikeRun);

        // Act
        await workouts.BeginActivity(ActivityType.Swimming, Swim.Pool(50));
        await workouts.BeginActivity(ActivityType.Cycling);

        // Assert
        workouts.IsSupported.ShouldBeTrue();
        _watch.Calls.ShouldBe(["begin Swimming 50", "begin Cycling"]);
    }

    [Fact]
    public async Task BeginActivity_WithoutAWorkout_Throws()
    {
        // Arrange
        var backend = new FakeHealthBackend { AppleWorkouts = _watch };
        using var health = HealthTests.CreateHealth(backend);
        using var workouts = new AppleWorkoutService(health, backend, TestWatchEvents.Unguarded);

        // Act
        var begin = () => workouts.BeginActivity(ActivityType.Cycling);

        // Assert
        await begin.ShouldThrowAsync<InvalidOperationException>();
        _watch.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task BeginActivity_OfASwimWithoutItsPlace_Throws()
    {
        // Arrange
        var backend = new FakeHealthBackend { AppleWorkouts = _watch };
        using var health = HealthTests.CreateHealth(backend);
        using var workouts = new AppleWorkoutService(health, backend, TestWatchEvents.Unguarded);
        await health.Activity.Start(ActivityType.SwimBikeRun);

        // Act
        var begin = () => workouts.BeginActivity(ActivityType.Swimming);

        // Assert
        var exception = await begin.ShouldThrowAsync<ArgumentException>();
        exception.Message.ShouldContain("Swim.OpenWater");
        _watch.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task BeginActivity_WhenTheWatchDoesNotAnswer_EndsAfterAWhile()
    {
        // Arrange
        _watch.Beginning = new TaskCompletionSource();
        var backend = new FakeHealthBackend { AppleWorkouts = _watch };
        using var health = HealthTests.CreateHealth(backend, clock: _clock);
        using var workouts = new AppleWorkoutService(health, backend, TestWatchEvents.Unguarded, _clock);
        await health.Activity.Start(ActivityType.SwimBikeRun);

        // Act
        var begin = workouts.BeginActivity(ActivityType.Cycling);
        _clock.Advance(TimeSpan.FromSeconds(11));

        // Assert
        var exception = await Should.ThrowAsync<TimeoutException>(() => begin);
        exception.Message.ShouldContain("Cycling");
    }

    [Fact]
    public async Task GetDetails_OfTheRunningWorkout_AsksForThatOne()
    {
        // Arrange
        var backend = new FakeHealthBackend { AppleWorkouts = _watch };
        using var health = HealthTests.CreateHealth(backend);
        using var workouts = new AppleWorkoutService(health, backend, TestWatchEvents.Unguarded);

        // Act
        var before = await workouts.GetDetails();
        await health.Activity.Start(ActivityType.Running);
        var active = await health.Activity.GetActive();
        await workouts.GetDetails();
        await workouts.GetDetails(active!.Id);
        await workouts.GetDetails("another");

        // Assert
        before.ShouldBeNull();
        _watch.Calls.ShouldBe(["details of the running one", "details of the running one", "details of another"]);
    }

    // By it GetDetails and the effort find the workout in Health.
    [Fact]
    public async Task Start_GivesTheWatchTheIdOfTheWorkout()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        using var health = HealthTests.CreateHealth(backend);

        // Act
        await health.Activity.Start(ActivityType.Running);
        var active = await health.Activity.GetActive();
        var ended = await health.Activity.End();

        // Assert
        backend.StartedWorkoutId.ShouldBe(active!.Id);
        ended!.Id.ShouldBe(active.Id);
    }

    [Fact]
    public void HeartRateZoneChanged_StopsWithTheService()
    {
        // Arrange
        var backend = new FakeHealthBackend { AppleWorkouts = _watch };
        using var health = HealthTests.CreateHealth(backend);
        var workouts = new AppleWorkoutService(health, backend, TestWatchEvents.Unguarded);
        var received = new List<int>();
        void OnZone(object? sender, HeartRateZone zone) => received.Add(zone.Number);
        workouts.HeartRateZoneChanged += OnZone;
        var raise = _watch.HeartRateZoneChanged;

        // Act
        raise?.Invoke(new HeartRateZone { Number = 3 });
        workouts.HeartRateZoneChanged -= OnZone;
        workouts.Dispose();

        // Assert
        received.ShouldBe([3]);
        _watch.HeartRateZoneChanged.ShouldBeNull();
    }

    // As watchOS/AppleWorkouts.swift writes it: without the properties that are nil.
    [Fact]
    public void Json_OfTheWatch_BecomesTheDetails()
    {
        // Arrange
        const string json = """
            [{"activities":[
                {"type":46,"isIndoor":false,"start":1798554600,"end":1798555200.5,"duration":590.5,"distance":412.5,"energy":80,
                 "averageHeartRate":131.5,"maxHeartRate":150,"minHeartRate":98},
                {"type":83,"isIndoor":false,"start":1798555200.5,"duration":12}],
              "heartRateZones":[{"maximum":128,"seconds":100},{"minimum":128,"maximum":140,"seconds":490.5},{"minimum":140,"seconds":0}],
              "effortScore":7}]
            """;

        // Act
        var details = JsonSerializer.Deserialize(json, HealthRecordsJson.Default.IReadOnlyListAppleWorkoutRecord)!.Single().ToDetails();

        // Assert
        var swim = details.Activities[0];
        swim.ActivityType.ShouldBe(ActivityType.Swimming);
        swim.StartTime.ToUnixTimeSeconds().ShouldBe(1798554600);
        (swim.EndTime - swim.StartTime).ShouldBe(TimeSpan.FromSeconds(600.5));
        swim.ActiveDuration.ShouldBe(TimeSpan.FromSeconds(590.5));
        (swim.Distance, swim.EnergyBurned).ShouldBe((412.5, 80));
        (swim.AverageHeartRate, swim.MaxHeartRate, swim.MinHeartRate).ShouldBe((131.5, 150, 98));
        var transition = details.Activities[1];
        transition.ActivityType.ShouldBe(ActivityType.Transition);
        transition.EndTime.ShouldBeNull();
        (transition.Distance, transition.AverageHeartRate).ShouldBe((null, null));
        details.HeartRateZones.ShouldBe(
        [
            new HeartRateZone { Number = 1, Maximum = 128, Duration = TimeSpan.FromSeconds(100) },
            new HeartRateZone { Number = 2, Minimum = 128, Maximum = 140, Duration = TimeSpan.FromSeconds(490.5) },
            new HeartRateZone { Number = 3, Minimum = 140 },
        ]);
        details.EffortScore.ShouldBe(7);
    }

    [Fact]
    public void ToActivityType_FindsWhatTheWatchStarted()
    {
        // Act
        var others = Enum.GetValues<ActivityType>()
            .Where(type =>
            {
                var started = HealthKitActivityTypes.Find(type);
                return started is not null && HealthKitActivityTypes.ToActivityType(started.Value.RawValue, started.Value.IsIndoor) != type;
            });

        // Assert
        others.ShouldBe([ActivityType.FrisbeeDisc], "HealthKit has it as disc sports.");
        HealthKitActivityTypes.ToActivityType(37, isIndoor: true).ShouldBe(ActivityType.Running);
        HealthKitActivityTypes.ToActivityType(9999, isIndoor: false).ShouldBe(ActivityType.Unknown);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task WriteHealthData_OfAnImpossibleEffort_SavesNothing(int score)
    {
        // Arrange
        var records = new HealthRecordsTests.FakeRecordsBackend();
        using var health = HealthTests.CreateHealth(new FakeHealthBackend { Records = records });

        // Act
        var result = await health.WriteHealthData(
            new WorkoutEffortWriteData { WorkoutId = "workout-1", Score = score }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.Error.ShouldBe(WriteHealthDataError.DtoConversionFailed);
        records.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task WriteHealthData_OfAnEffort_NamesItsWorkout()
    {
        // Arrange
        var records = new HealthRecordsTests.FakeRecordsBackend();
        using var health = HealthTests.CreateHealth(new FakeHealthBackend { Records = records });

        // Act
        var result = await health.WriteHealthData(
            new WorkoutEffortWriteData { WorkoutId = "workout-1", Score = 7 }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var saved = records.Saved.ShouldHaveSingleItem();
        (saved.Type, saved.Value, saved.WorkoutId).ShouldBe((HealthRecordType.WorkoutEffort, 7, "workout-1"));
    }

    private sealed class FakeAppleWorkouts : IAppleWorkoutBackend
    {
        public List<string> Calls { get; } = [];

        public TaskCompletionSource? Beginning { get; set; }

        public Action<HeartRateZone>? HeartRateZoneChanged { get; set; }

        public Task BeginActivityAsync(ActivityType activityType, Swim? swim)
        {
            Calls.Add($"begin {activityType} {swim?.PoolLengthMeters}".TrimEnd());
            return Beginning?.Task ?? Task.CompletedTask;
        }

        public Task<AppleWorkoutDetails?> GetDetailsAsync(string? workoutId)
        {
            Calls.Add($"details of {workoutId ?? "the running one"}");
            return Task.FromResult<AppleWorkoutDetails?>(null);
        }

        public Task<IReadOnlyList<HeartRateZone>> GetHeartRateZonesAsync()
        {
            return Task.FromResult<IReadOnlyList<HeartRateZone>>([]);
        }
    }
}
