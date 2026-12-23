using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Health;

public sealed class WatchiousHealthOptions
{
    // The page that a tap on a running workout's icon on the Wear OS watch face opens, such as Routes.Workout(). Without
    // one it opens the app as the user left it, as watchOS always does.
    public string? WorkoutRoute { get; set; }
}

public static class HealthServiceCollectionExtensions
{
    // builder.Services.AddWatchiousHealth(), then inject IHealthService. watchOS needs the HealthKit entitlement
    // (Platforms/watchOS/Entitlements.plist) and NSHealthShareUsageDescription / NSHealthUpdateUsageDescription in
    // Platforms/watchOS/Info.plist; the build fails without them (WATCHIOUS012).
    public static IServiceCollection AddWatchiousHealth(this IServiceCollection services, Action<WatchiousHealthOptions>? configure = null)
    {
        var options = new WatchiousHealthOptions();
        configure?.Invoke(options);
        services.AddSingleton<IHealthService>(provider =>
        {
            var backend = CreateBackend(provider, options);
            return new HealthService(backend, provider.GetRequiredService<WatchEvents>(), backend.IsSupported ? FileWorkoutStore.InAppData() : null);
        });
        return services;
    }

    private static IHealthBackend CreateBackend(IServiceProvider services, WatchiousHealthOptions options)
    {
#if ANDROID
        return new WearOS.WearOSHealthBackend(options.WorkoutRoute);
#else
        // The watchOS build runs .NET for iOS's runtime, which reports iOS; the preview and tests run on a desktop.
        return OperatingSystem.IsIOS()
            ? new HealthKitBackend(services.GetRequiredService<ILogger<HealthKitBackend>>())
            : new UnavailableHealthBackend();
#endif
    }
}

// Where no health sensors exist, such as the desktop preview.
internal sealed class UnavailableHealthBackend : IHealthBackend
{
    public bool IsSupported => false;

    public string PlatformName => "the desktop preview";

    public IReadOnlyCollection<HealthDataType> SupportedDataTypes { get; } = [HealthDataType.HeartRate, HealthDataType.ExerciseSession];

    public HealthDataSdk DataSdk => HealthDataSdk.Unknown;

    public string? DataOrigin => null;

    public Action<double, DateTimeOffset>? HeartRateReceived { get; set; }

    public Action? WorkoutEnded { get; set; }

    public Task<IList<string>> RequestPermissionsAsync(IList<HealthPermissionDto> permissions, CancellationToken cancellationToken)
    {
        return Task.FromResult<IList<string>>([.. permissions.Select(permission => permission.HealthDataType.ToString())]);
    }

    public Task StartWorkoutAsync(ActivityType activityType)
    {
        throw new PlatformNotSupportedException("Workouts need a watch's health sensors.");
    }

    public Task PauseWorkoutAsync()
    {
        throw new PlatformNotSupportedException("Workouts need a watch's health sensors.");
    }

    public Task ResumeWorkoutAsync()
    {
        throw new PlatformNotSupportedException("Workouts need a watch's health sensors.");
    }

    public Task EndWorkoutAsync()
    {
        throw new PlatformNotSupportedException("Workouts need a watch's health sensors.");
    }

    public Task<bool> RecoverWorkoutAsync()
    {
        return Task.FromResult(false);
    }

    public void Detach()
    {
    }
}
