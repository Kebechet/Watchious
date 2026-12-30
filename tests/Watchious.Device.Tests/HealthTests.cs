using System.Collections.Concurrent;
using System.Diagnostics;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;
using Watchious.Essentials;
using Watchious.Health;
using Xunit;

namespace Watchious.DeviceTests;

// On Wear OS with the emulator's made-up heart rate. The simulator can't be given HealthKit's permission without a tap, so there
// a workout can't start.
public sealed class HealthTests(IHealthService health, IDeviceInfo device) : IAsyncDisposable
{
    private static readonly TimeSpan MeasuringTime = TimeSpan.FromSeconds(60);

    public async ValueTask DisposeAsync()
    {
        await health.HeartRate.Stop();
        await health.Today.Stop();
        await health.Activity.End();
    }

    public async Task WatchHasWorkouts()
    {
        // Act
        var capabilities = await health.Activity.GetCapabilities();

        // Assert
        Assert.True(health.IsSupported);
        Assert.True(capabilities.IsSupported(ActivityType.Running));
        Assert.Contains(WorkoutMetric.HeartRate, capabilities.GetMetrics(ActivityType.Running));
    }

    public async Task WithoutAWorkoutThereIsNothingToEnd()
    {
        // Act
        var session = await health.Activity.GetActive();
        var workout = await health.Activity.End();

        // Assert
        Assert.Null(session);
        Assert.Null(workout);
    }

    public async Task WorkoutGoesThroughItsStates()
    {
        // Arrange
        await AllowAsync();
        var states = new ConcurrentQueue<WorkoutSessionState>();
        var ended = new ConcurrentQueue<WorkoutEndedEventArgs>();
        var heartRates = new ConcurrentQueue<HeartRateSample>();
        void OnStateChanged(object? sender, WorkoutSession session) => states.Enqueue(session.State);
        void OnWorkoutEnded(object? sender, WorkoutEndedEventArgs args) => ended.Enqueue(args);
        void OnHeartRateReceived(object? sender, HeartRateSample heartRate) => heartRates.Enqueue(heartRate);
        health.Activity.StateChanged += OnStateChanged;
        health.Activity.WorkoutEnded += OnWorkoutEnded;
        health.Activity.HeartRateReceived += OnHeartRateReceived;
        try
        {
            // Act
            await health.Activity.Start(ActivityType.Running, "Test run", new WorkoutOptions { ReplaceOtherAppsWorkout = true });
            var isRunning = await health.Activity.IsRunning();
            await Eventually.IsTrueAsync(() => !heartRates.IsEmpty, MeasuringTime);
            await health.Activity.Pause();
            var isPaused = await health.Activity.IsPaused();
            await health.Activity.Resume();
            var active = await health.Activity.GetActive();
            var workout = await health.Activity.End();

            // Assert
            Assert.True(isRunning);
            Assert.True(isPaused);
            Assert.Equal(ActivityType.Running, active?.ActivityType);
            Assert.NotNull(workout);
            Assert.Equal((ActivityType.Running, "Test run"), (workout.ActivityType, workout.Title));
            Assert.True(workout.AverageHeartRate > 0);
            Assert.Equal(("Watch", device.Manufacturer, device.Model), (workout.Device?.DeviceType, workout.Device?.Manufacturer, workout.Device?.Model));
            await Eventually.IsTrueAsync(() => !ended.IsEmpty);
            Assert.Equal(WorkoutEndReason.User, Assert.Single(ended).Reason);
            Assert.Equal([WorkoutSessionState.Running, WorkoutSessionState.Paused, WorkoutSessionState.Running], states);
            var isStillRunning = await health.Activity.IsRunning();
            Assert.False(isStillRunning);
        }
        finally
        {
            health.Activity.StateChanged -= OnStateChanged;
            health.Activity.WorkoutEnded -= OnWorkoutEnded;
            health.Activity.HeartRateReceived -= OnHeartRateReceived;
        }
    }

    public async Task WorkoutHasLapsAndGoals()
    {
        // Arrange
        await AllowAsync();
        var capabilities = await health.Activity.GetCapabilities();
        var ended = new ConcurrentQueue<WorkoutEndedEventArgs>();
        var heartRates = new ConcurrentQueue<HeartRateSample>();
        var reached = new ConcurrentQueue<WorkoutGoalReached>();
        void OnWorkoutEnded(object? sender, WorkoutEndedEventArgs args) => ended.Enqueue(args);
        void OnHeartRateReceived(object? sender, HeartRateSample heartRate) => heartRates.Enqueue(heartRate);
        void OnGoalReached(object? sender, WorkoutGoalReached goal) => reached.Enqueue(goal);
        health.Activity.WorkoutEnded += OnWorkoutEnded;
        health.Activity.HeartRateReceived += OnHeartRateReceived;
        health.Activity.GoalReached += OnGoalReached;
        var time = WorkoutGoal.Time(TimeSpan.FromSeconds(3), isRepeated: true);
        var options = new WorkoutOptions
        {
            ReplaceOtherAppsWorkout = true,
            PauseAutomatically = capabilities.CanPauseAutomatically(ActivityType.Running),
            Goals =
            [
                time, WorkoutGoal.Time(TimeSpan.FromHours(5)), WorkoutGoal.Distance(100_000), WorkoutGoal.Distance(50_000, isRepeated: true),
                WorkoutGoal.EnergyBurned(5000), WorkoutGoal.EnergyBurned(4000, isRepeated: true),
            ],
        };
        try
        {
            // Act
            await health.Activity.Start(ActivityType.Running, options: options);
            await Eventually.IsTrueAsync(() => !heartRates.IsEmpty && reached.Count > 1, MeasuringTime);
            var lap = await health.Activity.MarkLap();
            var laps = await health.Activity.GetLaps();
            await health.Activity.End();

            // Assert
            Assert.Equal((1, 1), (lap.Number, laps.Count));
            Assert.True(lap.AverageHeartRate > 0);
            Assert.True(lap.ActiveDuration >= TimeSpan.FromSeconds(6));
            Assert.All(reached, goal => Assert.Equal(time, goal.Goal));
            Assert.Equal([1, 2], reached.Take(2).Select(goal => goal.Count).ToArray());
            await Eventually.IsTrueAsync(() => !ended.IsEmpty);
            var args = Assert.Single(ended);
            Assert.Equal(2, args.Laps.Count);
            Assert.Equal((lap.EndTime, args.Workout.EndTime), (args.Laps[0].EndTime, args.Laps[1].EndTime));
        }
        finally
        {
            health.Activity.WorkoutEnded -= OnWorkoutEnded;
            health.Activity.HeartRateReceived -= OnHeartRateReceived;
            health.Activity.GoalReached -= OnGoalReached;
        }
    }

    public async Task HeartRateComesWithoutAWorkout()
    {
        // Arrange
        await AllowAsync();
        var readings = new ConcurrentQueue<HeartRateReading>();
        void OnHeartRateReceived(object? sender, HeartRateReading reading) => readings.Enqueue(reading);
        health.HeartRate.HeartRateReceived += OnHeartRateReceived;
        try
        {
            // Act
            await health.HeartRate.Start();
            await Eventually.IsTrueAsync(() => !readings.IsEmpty, MeasuringTime);
            await health.HeartRate.Stop();

            // Assert
            Assert.False(health.HeartRate.IsMonitoring);
            Assert.All(readings, reading => Assert.InRange(reading.HeartRate.BeatsPerMinute, 1, 250));
        }
        finally
        {
            health.HeartRate.HeartRateReceived -= OnHeartRateReceived;
        }
    }

    public async Task TodaysTotalsCome()
    {
        // Arrange
        Assert.SkipUnless(Watch.CanAllowHealth, "Only a tap can allow the app to use HealthKit.");
        var supported = await health.Today.GetSupported();
        Assert.SkipUnless(supported.Contains(DailyTotal.Steps), "This watch counts no steps.");
        var isAllowed = await health.Today.RequestPermission(supported);
        var received = new ConcurrentQueue<DailyTotals>();
        void OnTotalsReceived(object? sender, DailyTotals totals) => received.Enqueue(totals);
        health.Today.TotalsReceived += OnTotalsReceived;
        try
        {
            // Act
            var totals = await GetStepsAsync();
            await health.Today.Start(supported);
            await Eventually.IsTrueAsync(() => !received.IsEmpty, MeasuringTime);
            await health.Today.Stop();

            // Assert
            Assert.True(isAllowed);
            Assert.NotNull(totals.Steps);
            Assert.Null(totals.Distance);
            Assert.Equal(DateOnly.FromDateTime(DateTime.Now), totals.Day);
            Assert.False(health.Today.IsMonitoring);
        }
        finally
        {
            health.Today.TotalsReceived -= OnTotalsReceived;
        }
    }

    // Health Services drops the first answer when it hasn't set up its own daily counts yet, as on an emulator that has just
    // started ("Not updating daily steps, daily data is not initialized"), and tells a user's total again only at the next step.
    private async Task<DailyTotals> GetStepsAsync()
    {
        var clock = Stopwatch.StartNew();
        var totals = await health.Today.Get([DailyTotal.Steps]);
        while (totals.Steps is null && clock.Elapsed < MeasuringTime)
        {
            totals = await health.Today.Get([DailyTotal.Steps]);
        }

        return totals;
    }

    private async Task AllowAsync()
    {
        Assert.SkipUnless(Watch.CanAllowHealth, "Only a tap can allow the app to use HealthKit.");
        var result = await health.RequestPermissions(
        [
            new HealthPermissionDto { HealthDataType = HealthDataType.ExerciseSession, PermissionType = PermissionType.Read | PermissionType.Write },
            new HealthPermissionDto { HealthDataType = HealthDataType.HeartRate, PermissionType = PermissionType.Read },
        ]);
        Assert.True(result.IsSuccess);
    }
}
