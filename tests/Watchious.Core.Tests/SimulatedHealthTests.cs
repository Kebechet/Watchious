using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Enums.Errors;
using Kebechet.Types.Health.Extensions;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;
using Kebechet.Types.Health.Models.Metrics.Write;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.Health;
using Watchious.Navigation;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

// The workouts and the heart rate of the preview's and live mode's watch.
public sealed class SimulatedHealthTests : IDisposable
{
    private static readonly HealthPermissionDto[] WorkoutPermissions =
    [
        new() { HealthDataType = HealthDataType.HeartRate, PermissionType = PermissionType.Read },
        new() { HealthDataType = HealthDataType.ExerciseSession, PermissionType = PermissionType.Write },
    ];

    private readonly ManualClock _clock = new();
    private readonly List<ServiceProvider> _providers = [];

    public void Dispose()
    {
        _providers.ForEach(provider => provider.Dispose());
    }

    [Theory]
    [InlineData(nameof(PreviewPlatform.WearOS))]
    [InlineData(nameof(PreviewPlatform.watchOS))]
    public async Task Workout_MeasuresTheUserOfThePage(string platform)
    {
        // Arrange
        var health = CreateHealth(CreateWatch(platform, new() { Speed = 12 }));
        var heartRates = new List<double>();
        var metrics = new List<WorkoutMetrics>();
        health.Activity.HeartRateReceived += (_, heartRate) => heartRates.Add(heartRate.BeatsPerMinute);
        health.Activity.MetricsReceived += (_, received) => metrics.Add(received);
        await AskAsync(health);

        // Act
        await health.Activity.Start(ActivityType.Running);
        Advance(seconds: 60);
        var workout = await health.Activity.End();
        Advance(seconds: 5);

        // Assert
        heartRates.Count.ShouldBe(60);
        heartRates[0].ShouldBeLessThan(80);
        heartRates[^1].ShouldBeInRange(145, 165);
        metrics[^1].Distance!.Value.ShouldBe(200, 0.01);
        metrics[^1].Speed!.Value.ShouldBe(12 / 3.6, 0.001);
        metrics[^1].EnergyBurned!.Value.ShouldBeInRange(3, 12);
        workout!.MaxHeartRate.ShouldBe(heartRates.Max());
        workout.DataSdk.ShouldBe(platform == nameof(PreviewPlatform.WearOS) ? HealthDataSdk.GoogleHealthServices : HealthDataSdk.AppleHealthKit);
    }

    [Fact]
    public async Task Workout_WhilePaused_CountsNothing()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.WearOS), new() { Speed = 18 }));
        await AskAsync(health);
        await health.Activity.Start(ActivityType.Running);
        Advance(seconds: 10);

        // Act
        await health.Activity.Pause();
        var isPaused = await health.Activity.IsPaused();
        Advance(seconds: 100);
        await health.Activity.Resume();
        Advance(seconds: 10);
        var metrics = await health.Activity.GetMetrics();

        // Assert
        isPaused.ShouldBeTrue();
        metrics!.Distance!.Value.ShouldBe(100, 0.01);
    }

    [Fact]
    public async Task Workout_ThatPausesAutomatically_RunsOnlyWhileTheUserMoves()
    {
        // Arrange
        var watch = CreateWatch(nameof(PreviewPlatform.WearOS), new() { Speed = 18 });
        var health = CreateHealth(watch);
        await AskAsync(health);
        await health.Activity.Start(ActivityType.Running, options: new WorkoutOptions { PauseAutomatically = true });
        Advance(seconds: 10);

        // Act
        watch.Settings = watch.Settings with { Speed = 0 };
        Advance(seconds: 20);
        var isPaused = await health.Activity.IsPaused();
        watch.Settings = watch.Settings with { Speed = 18 };
        Advance(seconds: 10);
        var isPausedAfterwards = await health.Activity.IsPaused();
        var lap = await health.Activity.MarkLap();

        // Assert
        isPaused.ShouldBeTrue();
        isPausedAfterwards.ShouldBeFalse();
        lap.ActiveDuration.TotalSeconds.ShouldBe(20, 2);
        (lap.EndTime - lap.StartTime).ShouldBe(TimeSpan.FromSeconds(40));
        lap.Distance!.Value.ShouldBe(100, 10);
    }

    [Fact]
    public async Task Workout_ThatTheUserPaused_IsNotResumedAutomatically()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.WearOS), new() { Speed = 18 }));
        await AskAsync(health);
        await health.Activity.Start(ActivityType.Running, options: new WorkoutOptions { PauseAutomatically = true });

        // Act
        await health.Activity.Pause();
        Advance(seconds: 10);
        var isPaused = await health.Activity.IsPaused();

        // Assert
        isPaused.ShouldBeTrue();
    }

    [Theory]
    [InlineData(nameof(PreviewPlatform.watchOS), nameof(ActivityType.Running))]
    [InlineData(nameof(PreviewPlatform.WearOS), nameof(ActivityType.Yoga))]
    public async Task Start_WithAnAutomaticPauseThatTheWatchDoesNotHave_Throws(string platform, string activityType)
    {
        // Arrange
        var health = CreateHealth(CreateWatch(platform, new()));
        await AskAsync(health);
        var type = Enum.Parse<ActivityType>(activityType);

        // Act
        var capabilities = await health.Activity.GetCapabilities();
        var exception = await Should.ThrowAsync<WorkoutStartException>(
            () => health.Activity.Start(type, options: new WorkoutOptions { PauseAutomatically = true }));

        // Assert
        capabilities.CanPauseAutomatically(type).ShouldBeFalse();
        exception.Error.ShouldBe(WorkoutStartError.AutomaticPauseNotSupported);
    }

    [Fact]
    public async Task Workout_WithItsRoute_FollowsThePagesRoute()
    {
        // Arrange
        var watch = CreateWatch(nameof(PreviewPlatform.WearOS), new() { Speed = 12 });
        var health = CreateHealth(watch);
        var isRouteAllowed = await health.Activity.RequestRoutePermission(TestContext.Current.CancellationToken);
        await AskAsync(health);

        // Act
        await health.Activity.Start(ActivityType.Running, options: new WorkoutOptions { RecordRoute = true });
        Advance(seconds: 5);
        watch.Settings = watch.Settings with { IsPositionFound = false };
        Advance(seconds: 5);
        var route = await health.Activity.GetRoute();

        // Assert
        isRouteAllowed.ShouldBeTrue();
        route.Count.ShouldBe(5);
        route.Select(location => location.Latitude).Distinct().Count().ShouldBe(5);
    }

    [Theory]
    [InlineData(nameof(PreviewPlatform.WearOS), nameof(ActivityType.Running), nameof(PermissionStatus.Denied), WorkoutStartError.MissingPermission)]
    [InlineData(nameof(PreviewPlatform.watchOS), nameof(ActivityType.Running), nameof(PermissionStatus.Denied), WorkoutStartError.MissingPermission)]
    [InlineData(nameof(PreviewPlatform.WearOS), nameof(ActivityType.Running), nameof(PermissionStatus.Disabled), WorkoutStartError.LocationTurnedOff)]
    [InlineData(nameof(PreviewPlatform.WearOS), nameof(ActivityType.Running), nameof(PermissionStatus.Limited), WorkoutStartError.MissingLocationPermission)]
    [InlineData(nameof(PreviewPlatform.WearOS), nameof(ActivityType.Yoga), nameof(PermissionStatus.Granted), WorkoutStartError.RouteNotSupported)]
    public async Task Start_WithoutWhatTheWorkoutNeeds_SaysWhat(string platform, string activityType, string answer, WorkoutStartError error)
    {
        // Arrange
        var health = CreateHealth(CreateWatch(platform, new() { PermissionAnswer = Enum.Parse<PermissionStatus>(answer) }));
        await AskAsync(health);
        await health.Activity.RequestRoutePermission(TestContext.Current.CancellationToken);

        // Act
        var exception = await Should.ThrowAsync<WorkoutStartException>(
            () => health.Activity.Start(Enum.Parse<ActivityType>(activityType), options: new WorkoutOptions { RecordRoute = true }));

        // Assert
        exception.Error.ShouldBe(error);
        (await health.Activity.IsRunning()).ShouldBeFalse();
    }

    [Theory]
    [InlineData(nameof(PreviewPlatform.WearOS), HealthPermissionStatus.Denied, HealthPermissionStatus.Denied, HealthPermissionStatus.Granted, HealthPermissionStatus.Granted)]
    [InlineData(nameof(PreviewPlatform.watchOS), HealthPermissionStatus.Undisclosed, HealthPermissionStatus.NotDetermined, HealthPermissionStatus.Undisclosed, HealthPermissionStatus.Granted)]
    public async Task Permissions_AreThoseOfThePlatform(
        string platform, HealthPermissionStatus readBefore, HealthPermissionStatus writeBefore, HealthPermissionStatus read, HealthPermissionStatus write)
    {
        // Arrange
        var health = CreateHealth(CreateWatch(platform, new()));

        // Act
        var before = await health.GetPermissionStatuses(WorkoutPermissions, TestContext.Current.CancellationToken);
        var first = await AskAsync(health);
        var second = await AskAsync(health);
        var after = await health.GetPermissionStatuses(WorkoutPermissions, TestContext.Current.CancellationToken);

        // Assert
        before.Select(status => status.Status).ShouldBe([readBefore, writeBefore]);
        after.Select(status => status.Status).ShouldBe([read, write]);
        first.IsSuccess.ShouldBeTrue();
        first.IsPermissionScreenShown.ShouldBeTrue();
        second.IsPermissionScreenShown.ShouldBeFalse();
    }

    // Wear OS asks a second time after a refusal, and then no more.
    [Theory]
    [InlineData(nameof(PreviewPlatform.WearOS), 2)]
    [InlineData(nameof(PreviewPlatform.watchOS), 1)]
    public async Task Permissions_ThatTheUserRefuses_AreAskedAsOftenAsOnTheWatch(string platform, int times)
    {
        // Arrange
        var health = CreateHealth(CreateWatch(platform, new() { PermissionAnswer = PermissionStatus.Denied }));
        var shown = 0;

        // Act
        for (var i = 0; i < 4; i++)
        {
            var result = await AskAsync(health);
            result.Error.ShouldBe(RequestPermissionError.MissingPermissions);
            shown += result.IsPermissionScreenShown ? 1 : 0;
        }

        // Assert
        shown.ShouldBe(times);
    }

    [Fact]
    public async Task HeartRate_OnWearOS_IsLive_AndFollowsThePage()
    {
        // Arrange
        var watch = CreateWatch(nameof(PreviewPlatform.WearOS), new() { HeartRate = 90 });
        var health = CreateHealth(watch);
        var readings = new List<HeartRateReading>();
        health.HeartRate.HeartRateReceived += (_, reading) => readings.Add(reading);
        await Should.ThrowAsync<PermissionException>(health.HeartRate.Start);
        await AskAsync(health);

        // Act
        await health.HeartRate.Start();
        Advance(seconds: 1);
        watch.Settings = watch.Settings with { HeartRate = 170 };
        Advance(seconds: 1);
        await health.HeartRate.Stop();
        Advance(seconds: 5);

        // Assert
        readings.Select(reading => reading.HeartRate.BeatsPerMinute).ShouldBe([90, 170]);
        readings.ShouldAllBe(reading => reading.IsLive);
    }

    // As HealthKit: one that the watch recorded, and live ones only during a workout.
    [Fact]
    public async Task HeartRate_OnAnAppleWatch_IsLiveOnlyDuringAWorkout()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.watchOS), new()));
        var readings = new List<HeartRateReading>();
        health.HeartRate.HeartRateReceived += (_, reading) => readings.Add(reading);
        await AskAsync(health);

        // Act
        await health.HeartRate.Start();
        Advance(seconds: 10);
        var recorded = readings.ToList();
        await health.Activity.Start(ActivityType.MindAndBody, options: new WorkoutOptions { SaveInHealth = false });
        Advance(seconds: 3);

        // Assert
        recorded.ShouldHaveSingleItem().IsLive.ShouldBeFalse();
        readings.Skip(1).Select(reading => reading.IsLive).ShouldBe([true, true, true]);
    }

    [Fact]
    public async Task HeartRateHandler_GetsManyAtOnce_OnceTheUserAllowsTheBackground()
    {
        // Arrange
        var log = new HeartRateLog();
        var health = CreateHealth(
            CreateWatch(nameof(PreviewPlatform.WearOS), new()),
            services => services.AddSingleton<IHeartRateHandler>(log));

        // Act
        await AskAsync(health);
        Advance(seconds: 120);
        var isReceivedBefore = log.Received.Task.IsCompleted;
        var result = await AskAsync(health, canRequestBackgroundRead: true);
        Advance(seconds: 60);
        var received = await log.Received.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // Assert
        isReceivedBefore.ShouldBeFalse();
        result.BackgroundReadStatus.ShouldBe(HealthPermissionStatus.Granted);
        received.Count.ShouldBe(6);
        received.Select(heartRate => heartRate.Timestamp).ShouldBeInOrder();
    }

    [Fact]
    public async Task Workout_EndsWithTheApp()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.WearOS), new()));
        var count = 0;
        health.Activity.MetricsReceived += (_, _) => count++;
        await AskAsync(health);
        await health.Activity.Start(ActivityType.Running);
        Advance(seconds: 2);

        // Act
        await _providers.Single().DisposeAsync();
        Advance(seconds: 5);

        // Assert
        count.ShouldBe(2);
    }

    [Fact]
    public async Task Today_CountsTheUserOfThePage()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.WearOS), new() { Speed = 6 }));
        var received = new List<DailyTotals>();
        health.Today.TotalsReceived += (_, totals) => received.Add(totals);
        var isAllowed = await health.Today.RequestPermission([DailyTotal.Steps, DailyTotal.Distance], TestContext.Current.CancellationToken);

        // Act
        await health.Today.Start([DailyTotal.Steps, DailyTotal.Distance]);
        Advance(seconds: 60);
        await health.Today.Stop();
        var count = received.Count;
        Advance(seconds: 5);

        // Assert
        isAllowed.ShouldBeTrue();
        received.Count.ShouldBe(count);
        var first = received.First(totals => totals.Distance is not null);
        (received[^1].Distance - first.Distance)!.Value.ShouldBe(100, 0.01);
        (received[^1].Steps - first.Steps)!.Value.ShouldBeInRange(100, 180);
        received[^1].EnergyBurned.ShouldBeNull();
        received[^1].Day.ShouldBe(DateOnly.FromDateTime(_clock.GetLocalNow().DateTime));
    }

    [Theory]
    [InlineData(nameof(PreviewPlatform.WearOS))]
    [InlineData(nameof(PreviewPlatform.watchOS))]
    public async Task Today_WithoutAskingTheUser_Throws(string platform)
    {
        // Arrange
        var health = CreateHealth(CreateWatch(platform, new()));

        // Act
        var get = () => health.Today.Get([DailyTotal.Steps]);

        // Assert
        await get.ShouldThrowAsync<PermissionException>();
    }

    // An Apple Watch doesn't tell the app, which gets no values.
    [Fact]
    public async Task Today_RefusedOnAnAppleWatch_HasNoValues()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.watchOS), new() { PermissionAnswer = PermissionStatus.Denied }));
        var isAllowed = await health.Today.RequestPermission([DailyTotal.Steps], TestContext.Current.CancellationToken);

        // Act
        var totals = await health.Today.Get([DailyTotal.Steps]);

        // Assert
        isAllowed.ShouldBeTrue();
        totals.Steps.ShouldBeNull();
    }

    [Theory]
    [InlineData(nameof(PreviewPlatform.WearOS), true)]
    [InlineData(nameof(PreviewPlatform.watchOS), false)]
    public void PermissionSettings_OpenOnlyOnWearOS(string platform, bool isOpened)
    {
        // Arrange
        var health = CreateHealth(CreateWatch(platform, new()));

        // Act
        var result = health.OpenPermissionSettings();

        // Assert
        result.IsSuccess.ShouldBe(isOpened);
    }

    [Fact]
    public async Task Records_OnWearOS_Throw()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.WearOS), new()));

        // Act & Assert
        await Should.ThrowAsync<FeatureNotSupportedException>(
            () => health.GetHealthData<StepsDto>(LastWeek, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Records_HaveAWeekThatEndsWithToday()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.watchOS), new() { Speed = 12 }));
        var cancellationToken = TestContext.Current.CancellationToken;
        Advance(seconds: 60);

        // Act
        var days = await health.GetAggregatedHealthDataByCalendarPeriod<StepsDto>(
            LastWeek, CalendarUnit.Day, 1, TimeZoneInfo.Local, cancellationToken: cancellationToken);
        var samples = await health.GetHealthData<StepsDto>(LastWeek, cancellationToken: cancellationToken);
        var rings = await health.GetHealthData<ActivityRingsDto>(LastWeek, cancellationToken: cancellationToken);
        var nights = await health.GetHealthData<SleepSessionDto>(LastWeek, cancellationToken: cancellationToken);
        await health.Today.RequestPermission([DailyTotal.Steps], cancellationToken);
        var today = await health.Today.Get([DailyTotal.Steps]);

        // Assert
        days.Buckets.Count.ShouldBe(8);
        days.Buckets.Sum(day => day.Value).ShouldBe(samples.Records.Sum(sample => sample.Count));
        days.Buckets[^1].Value.ShouldBe(today.Steps!.Value);
        rings.Records.Count.ShouldBe(8);
        rings.Records[^1].Day.ShouldBe(today.Day);
        nights.Records.Count.ShouldBe(7);
        nights.Records.ShouldAllBe(night => night.Stages.Any(stage => stage.Type == SleepStageType.Deep));
    }

    [Fact]
    public async Task Records_ThatTheAppSaves_AreThereToRead()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.watchOS), new()));
        var cancellationToken = TestContext.Current.CancellationToken;
        var now = _clock.GetUtcNow();
        var session = new MindfulnessSessionWriteData { StartTime = now.AddMinutes(-1), EndTime = now };

        // Act
        var before = await health.GetHealthData<MindfulnessSessionDto>(LastWeek, cancellationToken: cancellationToken);
        var saved = await health.WriteHealthData(session, cancellationToken: cancellationToken);
        var after = await health.GetHealthData<MindfulnessSessionDto>(LastWeek, cancellationToken: cancellationToken);

        // Assert
        before.Records.ShouldBeEmpty();
        var record = after.Records.ShouldHaveSingleItem();
        record.Id.ShouldBe(saved.RecordIds.ShouldHaveSingleItem());
        (record.EndTime - record.StartTime).ShouldBe(TimeSpan.FromMinutes(1));
    }

    // The user's answer to a read can't be told apart from an empty Health, as on the watch.
    [Fact]
    public async Task Records_RefusedByTheUser_AreEmpty()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.watchOS), new() { PermissionAnswer = PermissionStatus.Denied }));
        var cancellationToken = TestContext.Current.CancellationToken;

        // Act
        var read = await health.GetHealthData<HeartRateDto>(LastWeek, cancellationToken: cancellationToken);
        var saved = await health.WriteHealthData(
            new HydrationWriteData { StartTime = _clock.GetUtcNow(), EndTime = _clock.GetUtcNow(), Volume = 0.25 }, cancellationToken: cancellationToken);

        // Assert
        read.IsSuccess.ShouldBeTrue();
        read.Records.ShouldBeEmpty();
        saved.Error.ShouldBe(WriteHealthDataError.PermissionDenied);
    }

    // One question for all that a page needs, after which nothing asks again.
    [Fact]
    public async Task Records_AfterOneQuestionForAll_NeedNoOther()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.watchOS), new()));
        var cancellationToken = TestContext.Current.CancellationToken;
        HealthPermissionDto[] permissions =
        [
            MetricDtoExtensions.GetRequiredPermission<SleepSessionDto>(), MetricDtoExtensions.GetRequiredWritePermission<MindfulnessSessionWriteData>(),
        ];
        var before = await health.GetPermissionStatuses(permissions, cancellationToken);

        // Act
        var first = await health.RequestPermissions(permissions, cancellationToken: cancellationToken);
        var second = await health.RequestPermissions(permissions, cancellationToken: cancellationToken);
        var nights = await health.GetHealthData<SleepSessionDto>(LastWeek, shouldCheckPermissions: false, cancellationToken);
        var saved = await health.WriteHealthData(
            new MindfulnessSessionWriteData { StartTime = _clock.GetUtcNow(), EndTime = _clock.GetUtcNow() }, shouldCheckPermissions: false, cancellationToken);

        // Assert
        before.Select(status => status.Status).ShouldBe([HealthPermissionStatus.Undisclosed, HealthPermissionStatus.NotDetermined]);
        (first.IsSuccess, first.IsPermissionScreenShown).ShouldBe((true, true));
        first.PermissionStatuses.Select(status => status.Status).ShouldBe([HealthPermissionStatus.Undisclosed, HealthPermissionStatus.Granted]);
        second.IsPermissionScreenShown.ShouldBeFalse();
        nights.Records.ShouldNotBeEmpty();
        saved.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Records_WithoutAskingTheUser_AreRefused()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.watchOS), new()));

        // Act
        var result = await health.GetHealthData<HeartRateDto>(LastWeek, shouldCheckPermissions: false, TestContext.Current.CancellationToken);

        // Assert
        result.Error.ShouldBe(ReadHealthDataError.PermissionDenied);
    }

    [Fact]
    public async Task Triathlon_HasItsSportsZonesAndEffort()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.watchOS), new() { Speed = 12 }));
        var workouts = _providers[^1].GetRequiredService<IAppleWorkoutService>();
        var cancellationToken = TestContext.Current.CancellationToken;
        var zonesWithTheHeartRate = new List<int>();
        workouts.HeartRateZoneChanged += OnZone;
        void OnZone(object? sender, HeartRateZone zone) => zonesWithTheHeartRate.Add(zone.Number);
        await AskAsync(health);

        // Act
        await health.Activity.Start(ActivityType.SwimBikeRun);
        await workouts.BeginActivity(ActivityType.Swimming, Swim.OpenWater);
        Advance(seconds: 60);
        await workouts.BeginActivity(ActivityType.Transition);
        Advance(seconds: 10);
        await workouts.BeginActivity(ActivityType.Running);
        Advance(seconds: 30);
        var running = await workouts.GetDetails();
        var ended = await health.Activity.End();
        workouts.HeartRateZoneChanged -= OnZone;
        var id = ended!.Id;
        await health.WriteHealthData(new WorkoutEffortWriteData { WorkoutId = id, Score = 4 }, cancellationToken: cancellationToken);
        var effort = await health.WriteHealthData(new WorkoutEffortWriteData { WorkoutId = id, Score = 8 }, cancellationToken: cancellationToken);
        var saved = await workouts.GetDetails(id);
        var after = await workouts.GetDetails();

        // Assert
        running!.Activities.Select(activity => activity.ActivityType).ShouldBe([ActivityType.Swimming, ActivityType.Transition, ActivityType.Running]);
        running.Activities[^1].EndTime.ShouldBeNull();
        running.EffortScore.ShouldBeNull();
        after.ShouldBeNull();
        effort.IsSuccess.ShouldBeTrue();
        saved!.EffortScore.ShouldBe(8);
        saved.Activities.Select(activity => activity.ActiveDuration.TotalSeconds).ShouldBe([60, 10, 30]);
        saved.Activities[^1].EndTime.ShouldBe(saved.Activities[^1].StartTime.AddSeconds(30));
        saved.Activities[1].Distance.ShouldBeNull();
        saved.Activities[2].Distance!.Value.ShouldBe(100, tolerance: 0.5);
        saved.Activities.Sum(activity => activity.EnergyBurned!.Value).ShouldBe(ended.EnergyBurned!.Value, tolerance: 0.001);
        saved.HeartRateZones.Sum(zone => zone.Duration.TotalSeconds).ShouldBe(100);
        zonesWithTheHeartRate.ShouldNotBeEmpty();
        saved.HeartRateZones[zonesWithTheHeartRate[^1] - 1].Duration.ShouldBeGreaterThan(TimeSpan.Zero);
    }

    // The watch measures each second, and a sport can begin between two.
    [Fact]
    public async Task ASport_EndsWhenTheNextBegins()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.watchOS), new() { Speed = 12 }));
        var workouts = _providers[^1].GetRequiredService<IAppleWorkoutService>();
        await AskAsync(health);
        await health.Activity.Start(ActivityType.SwimBikeRun);
        await workouts.BeginActivity(ActivityType.Cycling);
        Advance(seconds: 3);
        _clock.Advance(TimeSpan.FromMilliseconds(600));

        // Act
        await workouts.BeginActivity(ActivityType.Running);
        _clock.Advance(TimeSpan.FromMilliseconds(300));
        var ended = await health.Activity.End();
        var details = await workouts.GetDetails(ended!.Id);

        // Assert
        var (cycling, running) = (details!.Activities[0], details.Activities[1]);
        cycling.ActiveDuration.ShouldBe(TimeSpan.FromSeconds(3.6));
        cycling.EndTime.ShouldBe(running.StartTime);
        running.ActiveDuration.ShouldBe(TimeSpan.FromSeconds(0.3));
        running.EndTime.ShouldBe(running.StartTime.AddSeconds(0.3));
    }

    [Fact]
    public async Task AWorkoutWithoutSports_HasItsOwn()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.watchOS), new() { Speed = 12 }));
        var workouts = _providers[^1].GetRequiredService<IAppleWorkoutService>();
        await AskAsync(health);

        // Act
        await health.Activity.Start(ActivityType.Yoga);
        Advance(seconds: 5);
        await health.Activity.Pause();
        Advance(seconds: 20);
        await health.Activity.Resume();
        Advance(seconds: 5);
        var ended = await health.Activity.End();
        var details = await workouts.GetDetails(ended!.Id);

        // Assert
        var activity = details!.Activities.ShouldHaveSingleItem();
        activity.ActivityType.ShouldBe(ActivityType.Yoga);
        activity.ActiveDuration.ShouldBe(TimeSpan.FromSeconds(10));
        activity.Distance.ShouldBeNull();
    }

    [Fact]
    public async Task AWorkoutThatHealthDoesNotKeep_HasNoDetailsAndNoEffort()
    {
        // Arrange
        var health = CreateHealth(CreateWatch(nameof(PreviewPlatform.watchOS), new()));
        var workouts = _providers[^1].GetRequiredService<IAppleWorkoutService>();
        await AskAsync(health);
        await health.Activity.Start(ActivityType.Yoga, options: new WorkoutOptions { SaveInHealth = false });
        var ended = await health.Activity.End();

        // Act
        var details = await workouts.GetDetails(ended!.Id);
        var effort = await health.WriteHealthData(
            new WorkoutEffortWriteData { WorkoutId = ended.Id, Score = 3 }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        details.ShouldBeNull();
        effort.Error.ShouldBe(WriteHealthDataError.PlatformWriteFailed);
    }

    [Fact]
    public async Task HeartRateZones_AreNumberedWithoutGaps()
    {
        // Arrange
        CreateHealth(CreateWatch(nameof(PreviewPlatform.watchOS), new()));
        var workouts = _providers[^1].GetRequiredService<IAppleWorkoutService>();

        // Act
        var zones = await workouts.GetHeartRateZones();

        // Assert
        zones.Select(zone => zone.Number).ShouldBe([1, 2, 3, 4, 5]);
        zones.Skip(1).Select(zone => zone.Minimum).ShouldBe(zones.SkipLast(1).Select(zone => zone.Maximum));
        (zones[0].Minimum, zones[^1].Maximum).ShouldBe((null, null));
    }

    private HealthTimeRange LastWeek => new() { StartTime = _clock.GetLocalNow().Date.AddDays(-7), EndTime = _clock.GetLocalNow().AddMinutes(5) };

    private static Task<RequestPermissionResult> AskAsync(IHealthService health, bool canRequestBackgroundRead = false)
    {
        return health.RequestPermissions(WorkoutPermissions, canRequestBackgroundRead, TestContext.Current.CancellationToken);
    }

    private static PreviewWatch CreateWatch(string platform, PreviewSettings settings)
    {
        return new PreviewWatch(Enum.Parse<PreviewPlatform>(platform)) { Settings = settings };
    }

    private IHealthService CreateHealth(PreviewWatch watch, Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(TestWatchEvents.Unguarded);
        services.AddSingleton<TimeProvider>(_clock);
        services.AddSingleton(new DialogService(new WatchiousTexts()));
        PreviewEssentials.AddTo(services, watch);
        services.AddLogging(logging => logging.ClearProviders());
        services.AddWatchiousHealth();
        configure?.Invoke(services);
        var provider = services.BuildServiceProvider();
        _providers.Add(provider);
        return provider.GetRequiredService<IHealthService>();
    }

    private void Advance(int seconds)
    {
        for (var i = 0; i < seconds; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
        }
    }

    private sealed class HeartRateLog : IHeartRateHandler
    {
        public TaskCompletionSource<IReadOnlyList<HeartRateSample>> Received { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task OnHeartRatesReceivedAsync(IReadOnlyList<HeartRateSample> heartRates, CancellationToken cancellationToken)
        {
            Received.TrySetResult(heartRates);
            return Task.CompletedTask;
        }
    }
}
