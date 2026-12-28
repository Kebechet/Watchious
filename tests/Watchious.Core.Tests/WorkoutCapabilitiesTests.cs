using Kebechet.Types.Health.Enums;
using Shouldly;
using Watchious.Health;
using Xunit;

namespace Watchious.Core.Tests;

public class WorkoutCapabilitiesTests
{
    private static readonly WatchExercise HeartRate = new([WorkoutMetric.HeartRate]);

    [Fact]
    public void GetCapabilities_OnWearOS_HasWhatTheWatchHas()
    {
        // Arrange
        var watch = new Dictionary<ExerciseType, WatchExercise>
        {
            [ExerciseType.Running] = HeartRate with { CanPauseAutomatically = true },
            [ExerciseType.RowingMachine] = new([]),
        };

        // Act
        var capabilities = ExerciseTypes.GetCapabilities(watch);

        // Assert
        capabilities.ActivityTypes.ShouldBe([ActivityType.Rowing, ActivityType.Running]);
        capabilities.IsSupported(ActivityType.Running).ShouldBeTrue();
        capabilities.IsSupported(ActivityType.Tennis).ShouldBeFalse();
        capabilities.GetMetrics(ActivityType.Running).ShouldBe([WorkoutMetric.HeartRate]);
        capabilities.GetMetrics(ActivityType.Rowing).ShouldBeEmpty();
        capabilities.GetMetrics(ActivityType.Tennis).ShouldBeEmpty();
        capabilities.CanPauseAutomatically(ActivityType.Running).ShouldBeTrue();
        capabilities.CanPauseAutomatically(ActivityType.Rowing).ShouldBeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Find_ForASwim_GoesByItsPlace(bool isPool)
    {
        // Arrange
        var swim = isPool ? Swim.Pool(25) : Swim.OpenWater;
        var expected = isPool ? ExerciseType.SwimmingPool : ExerciseType.SwimmingOpenWater;
        var watch = new Dictionary<ExerciseType, WatchExercise>
        {
            [ExerciseType.SwimmingPool] = HeartRate,
            [ExerciseType.SwimmingOpenWater] = HeartRate,
        };
        var watchWithoutIt = watch.Where(type => type.Key != expected).ToDictionary();

        // Act
        var found = ExerciseTypes.Find(ActivityType.Swimming, new WorkoutOptions { Swim = swim }, watch);
        var missing = ExerciseTypes.Find(ActivityType.Swimming, new WorkoutOptions { Swim = swim }, watchWithoutIt);

        // Assert
        found.ShouldBe(expected);
        missing.ShouldBeNull();
    }

    [Fact]
    public void Find_TakesTheFirstExerciseTypeThatTheWatchHas()
    {
        // Arrange
        var both = new Dictionary<ExerciseType, WatchExercise> { [ExerciseType.RowingMachine] = HeartRate, [ExerciseType.Rowing] = HeartRate };
        var one = new Dictionary<ExerciseType, WatchExercise> { [ExerciseType.RowingMachine] = HeartRate };

        // Act
        var rowing = ExerciseTypes.Find(ActivityType.Rowing, WorkoutOptions.Default, both);
        var rowingMachine = ExerciseTypes.Find(ActivityType.Rowing, WorkoutOptions.Default, one);
        var unknownToWearOS = ExerciseTypes.Find(ActivityType.Pickleball, WorkoutOptions.Default, both);

        // Assert
        rowing.ShouldBe(ExerciseType.Rowing);
        rowingMachine.ShouldBe(ExerciseType.RowingMachine);
        unknownToWearOS.ShouldBeNull();
    }

    // The ones that HealthKit has no type for, or refuses as a workout session.
    [Fact]
    public void HealthKit_HasEveryOtherActivityType()
    {
        // Act
        var missing = Enum.GetValues<ActivityType>().Except(HealthKitActivityTypes.Capabilities.ActivityTypes);

        // Assert
        missing.ShouldBe(
        [
            ActivityType.BootCamp, ActivityType.Calisthenics, ActivityType.ExerciseClass, ActivityType.Paragliding, ActivityType.UnderwaterDiving,
        ]);
    }

    [Fact]
    public void HealthKit_RecordsAStationaryBikeAsCyclingIndoors()
    {
        // Act
        var outdoors = HealthKitActivityTypes.Find(ActivityType.Cycling);
        var stationary = HealthKitActivityTypes.Find(ActivityType.CyclingStationary);

        // Assert
        outdoors.ShouldBe(new HealthKitActivityType(13, HealthKitTypes.DistanceCycling));
        stationary.ShouldBe(new HealthKitActivityType(13, HealthKitTypes.DistanceCycling, IsIndoor: true));
    }

    [Fact]
    public void HealthKit_MeasuresTheDistanceOnlyWhereThereIsOne()
    {
        // Act
        var running = HealthKitActivityTypes.Capabilities.GetMetrics(ActivityType.Running);
        var yoga = HealthKitActivityTypes.Capabilities.GetMetrics(ActivityType.Yoga);

        // Assert
        running.ShouldBe([WorkoutMetric.HeartRate, WorkoutMetric.EnergyBurned, WorkoutMetric.Distance, WorkoutMetric.Route, WorkoutMetric.Speed]);
        yoga.ShouldBe([WorkoutMetric.HeartRate, WorkoutMetric.EnergyBurned, WorkoutMetric.Route]);
    }

    [Theory]
    [InlineData(ActivityType.Running, null, 55)]
    [InlineData(ActivityType.Running, WorkoutPlace.Outdoor, 55)]
    [InlineData(ActivityType.Running, WorkoutPlace.Indoor, 56)]
    [InlineData(ActivityType.Cycling, WorkoutPlace.Indoor, 9)]
    // This watch has no rowing machine, and no other kind of tennis.
    [InlineData(ActivityType.Rowing, WorkoutPlace.Indoor, 53)]
    [InlineData(ActivityType.Tennis, WorkoutPlace.Indoor, 76)]
    public void WearOS_HasItsOwnTypesIndoors(ActivityType activityType, WorkoutPlace? place, int expected)
    {
        // Arrange
        var watch = new[] { ExerciseType.Running, ExerciseType.RunningTreadmill, ExerciseType.Biking, ExerciseType.BikingStationary, ExerciseType.Rowing, ExerciseType.Tennis }
            .ToDictionary(type => type, _ => HeartRate);

        // Act
        var exerciseType = ExerciseTypes.Find(activityType, new WorkoutOptions { Place = place }, watch);

        // Assert
        exerciseType.ShouldBe((ExerciseType)expected);
    }

    [Fact]
    public void HealthKit_AsksOnlyForWhatTheAppsWorkoutsMeasure()
    {
        // Act
        var cyclingApp = HealthKitActivityTypes.GetMeasured([ActivityType.Cycling, ActivityType.Yoga]);
        var anyApp = HealthKitActivityTypes.GetMeasured(null);

        // Assert
        cyclingApp.ShouldBe(HealthKitTypes.HeartRate | HealthKitTypes.ActiveEnergy | HealthKitTypes.DistanceCycling);
        anyApp.HasFlag(HealthKitTypes.DistanceWalkingRunning | HealthKitTypes.DistanceRowing | HealthKitTypes.DistanceSwimming).ShouldBeTrue();
        anyApp.HasFlag(HealthKitTypes.Steps).ShouldBeFalse();
    }

    [Fact]
    public async Task Start_ASwimWithoutItsPlace_Throws()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        using var health = HealthTests.CreateHealth(backend);

        // Act
        var start = () => health.Activity.Start(ActivityType.Swimming);

        // Assert
        var exception = await start.ShouldThrowAsync<ArgumentException>();
        exception.Message.ShouldContain("Swim.Pool");
        backend.Calls.ShouldBeEmpty();
        var active = await health.Activity.GetActive();
        active.ShouldBeNull();
    }

    [Fact]
    public async Task Start_ASwim_TellsTheWatchThePoolLength()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        using var health = HealthTests.CreateHealth(backend);

        // Act
        await health.Activity.Start(ActivityType.Swimming, options: new WorkoutOptions { Swim = Swim.Pool(33.3) });

        // Assert
        backend.StartOptions!.Swim!.PoolLengthMeters.ShouldBe(33.3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-25)]
    public void Pool_WithoutALength_Throws(double lengthMeters)
    {
        // Act
        var pool = () => Swim.Pool(lengthMeters);

        // Assert
        pool.ShouldThrow<ArgumentOutOfRangeException>();
    }
}
