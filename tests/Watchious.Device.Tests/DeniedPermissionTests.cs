using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Enums.Errors;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;
using Kebechet.Types.Health.Models.Metrics.Write;
using Watchious.Audio;
using Watchious.Essentials;
using Watchious.Health;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class DeniedPermissionTests(
    ILocalNotifications notifications,
    IGeolocation geolocation,
    IPedometer pedometer,
    IAudioManager audio,
    IHealthService health)
{
    public async Task NotificationIsRefused()
    {
        // Arrange
        Assert.SkipUnless(Watch.CanDenyNotifications, "The simulator can't take the permission away.");

        // Act
        var isAllowed = await notifications.RequestPermissionAsync();

        // Assert
        Assert.False(isAllowed);
        await Assert.ThrowsAsync<PermissionException>(() => notifications.ShowAsync(new LocalNotification(1, "Title")));
    }

    public async Task LocationIsRefused()
    {
        // Assert
        await Assert.ThrowsAsync<PermissionException>(() => geolocation.GetLocationAsync());
        await Assert.ThrowsAsync<PermissionException>(() => geolocation.StartListeningForegroundAsync(new GeolocationListeningRequest()));
        Assert.False(geolocation.IsListeningForeground);
    }

    public async Task RecordingIsRefused()
    {
        // Arrange
        Assert.SkipUnless(Watch.CanAllowMicrophone, "The simulator would ask the user.");
        using var recorder = audio.CreateRecorder();

        // Assert
        await Assert.ThrowsAsync<PermissionException>(recorder.StartAsync);
        Assert.False(recorder.IsRecording);
    }

    public async Task StepsAreRefused()
    {
        // Arrange
        Assert.SkipUnless(pedometer.IsSupported, "This watch counts no steps.");

        // Assert
        await Assert.ThrowsAsync<PermissionException>(pedometer.StartAsync);
        Assert.False(pedometer.IsMonitoring);
    }

    public async Task TodaysTotalsAreRefused()
    {
        // Arrange
        var supported = await health.Today.GetSupported();
        Assert.SkipUnless(supported.Contains(DailyTotal.Steps), "This watch counts no steps.");

        // Assert
        await Assert.ThrowsAsync<PermissionException>(() => health.Today.Get([DailyTotal.Steps]));
        await Assert.ThrowsAsync<PermissionException>(() => health.Today.Start([DailyTotal.Steps]));
        Assert.False(health.Today.IsMonitoring);
    }

    // Only an Apple Watch keeps any, and its answers go through the same way whether they are records or a refusal.
    public async Task RecordsAreRefused()
    {
        // Arrange
        var now = DateTimeOffset.Now;
        var lastDay = new HealthTimeRange { StartTime = now.AddDays(-1), EndTime = now };
        var session = new MindfulnessSessionWriteData { StartTime = now.AddMinutes(-1), EndTime = now };
        if (OperatingSystem.IsAndroid())
        {
            await Assert.ThrowsAsync<FeatureNotSupportedException>(() => health.GetHealthData<StepsDto>(lastDay, shouldCheckPermissions: false));
            return;
        }

        // Act
        var steps = await health.GetHealthData<StepsDto>(lastDay, shouldCheckPermissions: false);
        var sum = await health.GetAggregatedHealthData<StepsDto>(lastDay, shouldCheckPermissions: false);
        var rings = await health.GetHealthData<ActivityRingsDto>(lastDay, shouldCheckPermissions: false);
        var saved = await health.WriteHealthData(session, shouldCheckPermissions: false);
        var earliest = await health.GetEarliestAccessibleDateTime<SleepSessionDto>();

        // Assert
        Assert.Equal(ReadHealthDataError.PermissionDenied, steps.Error);
        Assert.Equal(ReadHealthDataError.PermissionDenied, sum.Error);
        Assert.Equal(ReadHealthDataError.PermissionDenied, rings.Error);
        Assert.Equal(WriteHealthDataError.PermissionDenied, saved.Error);
        Assert.True(earliest < DateTime.UtcNow);
    }

    public async Task WorkoutIsRefused()
    {
        // Act
        var exception = await Assert.ThrowsAsync<WorkoutStartException>(() => health.Activity.Start(ActivityType.Running));

        // Assert
        Assert.Equal(WorkoutStartError.MissingPermission, exception.Error);
        var isRunning = await health.Activity.IsRunning();
        Assert.False(isRunning);
    }

    public async Task HealthTellsWhatIsMissing()
    {
        // Arrange
        Assert.SkipUnless(Watch.CanAllowHealth, "HealthKit would ask the user.");
        var heartRate = new HealthPermissionDto { HealthDataType = HealthDataType.HeartRate, PermissionType = PermissionType.Read };

        // Act
        var result = await health.RequestPermissions([heartRate]);

        // Assert
        Assert.Equal(RequestPermissionError.MissingPermissions, result.Error);
        Assert.Equal([heartRate], result.DeniedPermissions);
    }
}
