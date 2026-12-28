using System.Text.Json;
using Kebechet.Types.Health.Enums;
using Shouldly;
using Watchious.Essentials;
using Watchious.Health;
using Xunit;

namespace Watchious.Core.Tests;

// Plans for an Apple Watch's Workout app (IAppleWorkoutPlanService).
public class AppleWorkoutPlanTests
{
    private static readonly DateTime Tomorrow = new(2026, 12, 29, 7, 0, 0, DateTimeKind.Local);

    private static readonly CustomWorkoutPlan Intervals = new()
    {
        ActivityType = ActivityType.Running,
        Place = WorkoutPlace.Outdoor,
        Name = "6 × 400 m",
        WarmUp = new() { Goal = WorkoutGoal.Time(TimeSpan.FromMinutes(10)), Name = "Easy" },
        Blocks =
        [
            new()
            {
                Repeat = 6,
                Steps =
                [
                    new() { Goal = WorkoutGoal.Distance(400), Alert = WorkoutAlert.Speed(3.5, 4, isAverage: true) },
                    new() { Goal = WorkoutGoal.EnergyBurned(20), IsRecovery = true },
                ],
            },
        ],
        CoolDown = new(),
    };

    private readonly FakePlans _watch = new();

    public static TheoryData<WorkoutPlan> AllPlans =>
    [
        Intervals,
        new SingleGoalWorkoutPlan { ActivityType = ActivityType.Swimming, SwimPlace = SwimPlace.OpenWater, Goal = WorkoutGoal.Distance(1000) },
        new SingleGoalWorkoutPlan { ActivityType = ActivityType.Swimming, SwimPlace = SwimPlace.Pool },
        new SingleGoalWorkoutPlan { ActivityType = ActivityType.Walking, Place = WorkoutPlace.Indoor },
        new PacerWorkoutPlan { ActivityType = ActivityType.Running, Distance = 5000, Time = TimeSpan.FromMinutes(25) },
        new SwimBikeRunWorkoutPlan
        {
            Name = "Sunday",
            Sports =
            [
                new() { ActivityType = ActivityType.Swimming, SwimPlace = SwimPlace.OpenWater },
                new() { ActivityType = ActivityType.Cycling, Place = WorkoutPlace.Outdoor },
                new() { ActivityType = ActivityType.Running },
            ],
        },
    ];

    public static TheoryData<WorkoutPlan> PlansWithoutSense =>
    [
        new CustomWorkoutPlan { ActivityType = ActivityType.Running, Blocks = [new() { Steps = [] }] },
        new CustomWorkoutPlan { ActivityType = ActivityType.Running, Blocks = [new() { Steps = [new()], Repeat = 0 }] },
        new CustomWorkoutPlan { ActivityType = ActivityType.Running, WarmUp = new() { Goal = WorkoutGoal.Distance(1000, isRepeated: true) } },
        new PacerWorkoutPlan { ActivityType = ActivityType.Running, Distance = 0, Time = TimeSpan.FromMinutes(25) },
        new PacerWorkoutPlan { ActivityType = ActivityType.Running, Distance = 5000, Time = TimeSpan.Zero },
        new SwimBikeRunWorkoutPlan { Sports = [] },
    ];

    [Fact]
    public async Task OtherWatches_ThrowForAll()
    {
        // Arrange
        var plans = new AppleWorkoutPlanService(backend: null);
        var scheduled = new ScheduledWorkoutPlan { Plan = Intervals, Date = Tomorrow };

        // Act & Assert
        plans.IsSupported.ShouldBeFalse();
        plans.MaximumScheduled.ShouldBe(0);
        await Should.ThrowAsync<FeatureNotSupportedException>(() => plans.OpenInWorkoutApp(Intervals));
        await Should.ThrowAsync<FeatureNotSupportedException>(() => plans.RequestPermission());
        await Should.ThrowAsync<FeatureNotSupportedException>(() => plans.Schedule(Intervals, Tomorrow));
        await Should.ThrowAsync<FeatureNotSupportedException>(() => plans.GetScheduled());
        await Should.ThrowAsync<FeatureNotSupportedException>(() => plans.Remove(scheduled));
        await Should.ThrowAsync<FeatureNotSupportedException>(() => plans.MarkComplete(scheduled));
    }

    [Theory]
    [MemberData(nameof(AllPlans), DisableDiscoveryEnumeration = true)]
    public void APlan_ComesBackAsItWas(WorkoutPlan plan)
    {
        // Act
        var json = JsonSerializer.Serialize(WorkoutPlanRecord.From(plan), WorkoutPlansJson.Default.WorkoutPlanRecord);
        var copy = JsonSerializer.Deserialize(json, WorkoutPlansJson.Default.WorkoutPlanRecord)!;

        // Assert
        var plans = new object[] { copy.ToPlan(), plan }.Select(value => JsonSerializer.Serialize(value, value.GetType())).ToList();
        copy.ToPlan().ShouldBeOfType(plan.GetType());
        plans[0].ShouldBe(plans[1]);
    }

    // For HealthKit it is cycling indoors.
    [Fact]
    public void AStationaryBike_IsIndoors()
    {
        // Act
        var record = WorkoutPlanRecord.From(new SingleGoalWorkoutPlan { ActivityType = ActivityType.CyclingStationary });

        // Assert
        record.Sport!.IsIndoor.ShouldBe(true);
        record.ToPlan().ShouldBeOfType<SingleGoalWorkoutPlan>().ActivityType.ShouldBe(ActivityType.CyclingStationary);
    }

    // WorkoutPlans.swift reads these names.
    [Fact]
    public void Json_ForTheWatch_IsWhatSwiftReads()
    {
        // Arrange
        var plan = Intervals with { Id = Guid.Parse("0b8f7c52-6d0a-4a52-8d8c-1b7a3c1f9e10") };

        // Act
        var json = JsonSerializer.Serialize(ScheduledWorkoutPlanRecord.From(plan, Tomorrow), WorkoutPlansJson.Default.ScheduledWorkoutPlanRecord);

        // Assert
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        root.GetProperty("date").EnumerateArray().Select(part => part.GetInt32()).ShouldBe([2026, 12, 29, 7, 0]);
        root.GetProperty("isComplete").GetBoolean().ShouldBeFalse();
        var planJson = root.GetProperty("plan");
        planJson.GetProperty("id").GetString().ShouldBe("0b8f7c52-6d0a-4a52-8d8c-1b7a3c1f9e10");
        planJson.GetProperty("kind").GetString().ShouldBe("Custom");
        planJson.GetProperty("sport").GetRawText().ShouldBe("""{"type":37,"isIndoor":false,"isPool":null}""");
        planJson.GetProperty("coolDown").GetRawText().ShouldBe("""{"isRecovery":false,"goal":null,"alert":null,"name":null}""");
        var block = planJson.GetProperty("blocks")[0];
        block.GetProperty("repeat").GetInt32().ShouldBe(6);
        block.GetProperty("steps")[0].GetRawText().ShouldBe(
            """{"isRecovery":false,"goal":{"kind":"Distance","value":400},"alert":{"kind":"Speed","minimum":3.5,"maximum":4,"isAverage":true},"name":null}""");
        block.GetProperty("steps")[1].GetRawText().ShouldBe("""{"isRecovery":true,"goal":{"kind":"EnergyBurned","value":20},"alert":null,"name":null}""");
    }

    // WorkoutKit would end the app for most of them.
    [Theory]
    [MemberData(nameof(PlansWithoutSense), DisableDiscoveryEnumeration = true)]
    public async Task APlanWithoutSense_IsRefused(WorkoutPlan plan)
    {
        // Arrange
        var plans = new AppleWorkoutPlanService(_watch);

        // Act & Assert
        await Should.ThrowAsync<ArgumentException>(() => plans.OpenInWorkoutApp(plan));
        await Should.ThrowAsync<ArgumentException>(() => plans.Schedule(plan, Tomorrow));
        _watch.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Schedule_AsksTheUserAndForgetsTheSeconds()
    {
        // Arrange
        var plans = new AppleWorkoutPlanService(_watch);

        // Act
        var scheduled = await plans.Schedule(Intervals, Tomorrow.AddSeconds(42));
        var all = await plans.GetScheduled();
        await plans.MarkComplete(scheduled);
        var done = await plans.GetScheduled();
        await plans.Remove(scheduled);

        // Assert
        _watch.Calls.ShouldBe(["ask", "schedule", "complete", "remove"]);
        scheduled.Plan.ShouldBeSameAs(Intervals);
        scheduled.Date.ShouldBe(Tomorrow);
        all.ShouldHaveSingleItem().Plan.Id.ShouldBe(Intervals.Id);
        done.ShouldHaveSingleItem().IsComplete.ShouldBeTrue();
        _watch.Scheduled.ShouldBeEmpty();
    }

    [Fact]
    public async Task Schedule_WhenTheUserRefuses_Throws()
    {
        // Arrange
        _watch.Answer = PermissionStatus.Denied;
        var plans = new AppleWorkoutPlanService(_watch);

        // Act
        var schedule = () => plans.Schedule(Intervals, Tomorrow);

        // Assert
        await schedule.ShouldThrowAsync<PermissionException>();
        _watch.Scheduled.ShouldBeEmpty();
    }

    [Fact]
    public async Task Schedule_OfOneTooMany_Throws()
    {
        // Arrange
        var plans = new AppleWorkoutPlanService(_watch);
        await plans.Schedule(Intervals, Tomorrow);
        await plans.Schedule(Intervals, Tomorrow.AddDays(1));

        // Act
        var schedule = () => plans.Schedule(Intervals, Tomorrow.AddDays(2));

        // Assert
        var exception = await schedule.ShouldThrowAsync<InvalidOperationException>();
        exception.Message.ShouldContain("at most 2");
        _watch.Scheduled.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Schedule_OfAPlanThatTheWatchDrops_Throws()
    {
        // Arrange
        _watch.DropsPlans = true;
        var plans = new AppleWorkoutPlanService(_watch);

        // Act
        var schedule = () => plans.Schedule(Intervals, Tomorrow);

        // Assert
        var exception = await schedule.ShouldThrowAsync<InvalidOperationException>();
        exception.Message.ShouldContain("didn't take the plan");
    }

    [Fact]
    public async Task GetScheduled_IsSortedByTheDate()
    {
        // Arrange
        var plans = new AppleWorkoutPlanService(_watch);
        await plans.Schedule(Intervals, Tomorrow.AddDays(1));
        await plans.Schedule(Intervals, Tomorrow);

        // Act
        var scheduled = await plans.GetScheduled();

        // Assert
        scheduled.Select(plan => plan.Date).ShouldBe([Tomorrow, Tomorrow.AddDays(1)]);
    }

    [Fact]
    public void Pace_IsASpeed()
    {
        // Act
        var target = WorkoutAlert.Pace(TimeSpan.FromMinutes(5));
        var range = WorkoutAlert.Pace(slowest: TimeSpan.FromSeconds(500), fastest: TimeSpan.FromSeconds(250));

        // Assert
        (target.Kind, target.Minimum, target.Maximum).ShouldBe((WorkoutAlertKind.Speed, 1000 / 300.0, 1000 / 300.0));
        (range.Minimum, range.Maximum).ShouldBe((2, 4));
        Should.Throw<ArgumentOutOfRangeException>(() => WorkoutAlert.Pace(TimeSpan.Zero));
        Should.Throw<ArgumentOutOfRangeException>(() => WorkoutAlert.Pace(slowest: TimeSpan.FromMinutes(4), fastest: TimeSpan.FromMinutes(5)));
        Should.Throw<ArgumentOutOfRangeException>(() => WorkoutAlert.HeartRateZone(0));
    }

    private sealed class FakePlans : IAppleWorkoutPlanBackend
    {
        public List<string> Calls { get; } = [];

        public List<ScheduledWorkoutPlanRecord> Scheduled { get; } = [];

        public PermissionStatus Answer { get; set; } = PermissionStatus.Granted;

        public bool DropsPlans { get; set; }

        public int MaximumScheduled => 2;

        public Task OpenAsync(WorkoutPlanRecord plan)
        {
            Calls.Add("open");
            return Task.CompletedTask;
        }

        public Task<PermissionStatus> RequestPermissionAsync()
        {
            Calls.Add("ask");
            return Task.FromResult(Answer);
        }

        public Task ScheduleAsync(ScheduledWorkoutPlanRecord scheduled)
        {
            Calls.Add("schedule");
            if (!DropsPlans)
            {
                Scheduled.Add(scheduled);
            }

            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ScheduledWorkoutPlanRecord>> GetScheduledAsync()
        {
            return Task.FromResult<IReadOnlyList<ScheduledWorkoutPlanRecord>>([.. Scheduled]);
        }

        public Task RemoveAsync(ScheduledWorkoutPlanRecord scheduled)
        {
            Calls.Add("remove");
            Scheduled.RemoveAt(Find(scheduled));
            return Task.CompletedTask;
        }

        public Task MarkCompleteAsync(ScheduledWorkoutPlanRecord scheduled)
        {
            Calls.Add("complete");
            var index = Find(scheduled);
            Scheduled[index] = Scheduled[index] with { IsComplete = true };
            return Task.CompletedTask;
        }

        private int Find(ScheduledWorkoutPlanRecord scheduled)
        {
            return Scheduled.FindIndex(plan => plan.Plan.Id == scheduled.Plan.Id && plan.Date.SequenceEqual(scheduled.Date));
        }
    }
}
