using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Enums.Errors;
using Kebechet.Types.Health.Models;
using Watchious.Essentials;
using Watchious.Health;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class DeniedPermissionTests(
    ILocalNotifications notifications,
    IGeolocation geolocation,
    IPedometer pedometer,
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
