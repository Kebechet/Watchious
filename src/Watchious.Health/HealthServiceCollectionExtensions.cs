using System.Diagnostics.CodeAnalysis;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Health;

public sealed class WatchiousHealthOptions
{
    // The page that a tap on a running workout's icon on the Wear OS watch face opens, such as Routes.Workout(). Without
    // one it opens the app as the user left it, as watchOS always does.
    public string? WorkoutRoute { get; set; }

    // The workouts that the app offers. RequestPermissions for HealthDataType.ExerciseSession asks an Apple Watch's user for what
    // those measure; without it for what any workout does, which is nine kinds of distance on top.
    public IReadOnlyCollection<ActivityType>? ActivityTypes { get; set; }
}

public static class HealthServiceCollectionExtensions
{
    // builder.Services.AddWatchiousHealth(), then inject IHealthService. For watchOS the project declares the entitlement
    // HealthKit and the usage descriptions HealthRead and HealthWrite; the build fails without them (WATCHIOUS012).
    public static IServiceCollection AddWatchiousHealth(this IServiceCollection services, Action<WatchiousHealthOptions>? configure = null)
    {
        var options = new WatchiousHealthOptions();
        configure?.Invoke(options);
        services.AddSingleton<IHealthService>(provider =>
        {
            var backend = CreateBackend(provider, options);
            var events = provider.GetRequiredService<WatchEvents>();
            return new HealthService(
                backend,
                events,
                EndedWorkouts.InAppData(provider, events),
                new HeartRateService(backend, provider.GetRequiredService<IAppLifecycle>(), events, provider),
                backend.IsSupported ? FileWorkoutStore.InAppData() : null,
                backend.IsSupported ? RouteFiles.InAppData() : null);
        });
        // Started with the app, not when a page first asks for it: a workout that still runs has to be picked up soon, and one
        // that ended while the app was gone waits for its IWorkoutHandler.
        services.AddHostedService<HealthStartup>();
        return services;
    }

    public static IServiceCollection AddWorkoutHandler<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler>(this IServiceCollection services)
        where THandler : class, IWorkoutHandler
    {
        return services.AddTransient<IWorkoutHandler, THandler>();
    }

    public static IServiceCollection AddHeartRateHandler<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler>(this IServiceCollection services)
        where THandler : class, IHeartRateHandler
    {
        return services.AddTransient<IHeartRateHandler, THandler>();
    }

    private static IHealthBackend CreateBackend(IServiceProvider services, WatchiousHealthOptions options)
    {
#if ANDROID
        return new WearOS.WearOSHealthBackend(
            options.WorkoutRoute,
            services.GetRequiredService<IPermissions>(),
            services.GetRequiredService<IRuntimePermissions>(),
            services.GetRequiredService<IAppInfo>(),
            services.GetRequiredService<WatchiousTexts>(),
            services.GetRequiredService<ILogger<WearOS.WearOSHealthBackend>>());
#else
        // The watchOS build runs .NET for iOS's runtime, which reports iOS; the preview and tests run on a desktop.
        return OperatingSystem.IsIOS()
            ? new HealthKitBackend(options.ActivityTypes, services.GetRequiredService<IPermissions>(), services.GetRequiredService<ILogger<HealthKitBackend>>())
            : new UnavailableHealthBackend();
#endif
    }
}

// Creating the service starts it: it picks up what an earlier run of the app left.
internal sealed class HealthStartup(IServiceProvider services) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        services.GetRequiredService<IHealthService>();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}

// Where no health sensors exist, such as the desktop preview.
internal sealed class UnavailableHealthBackend : IHealthBackend, IHeartRateBackend
{
    public bool IsSupported => false;

    public string PlatformName => "the desktop preview";

    public IReadOnlyCollection<HealthDataType> SupportedDataTypes { get; } = HealthDataTypes.All;

    public HealthDataSdk DataSdk => HealthDataSdk.Unknown;

    public string? DataOrigin => null;

    public IHeartRateBackend HeartRate => this;

    public Action<double, DateTimeOffset>? HeartRateReceived { get; set; }

    public Action<IReadOnlyDictionary<WorkoutMetric, double>>? MetricsReceived { get; set; }

    public Action<IReadOnlyList<Location>>? LocationsReceived { get; set; }

    public Action<WorkoutSessionState, DateTimeOffset>? WorkoutStateChanged { get; set; }

    public Action<WorkoutEndReason, DateTimeOffset>? WorkoutEnded { get; set; }

    public HealthPermissionStatus GetPermissionStatus(HealthPermissionDto permission)
    {
        return HealthPermissionStatus.Unavailable;
    }

    public Task<PermissionAnswer> RequestPermissionsAsync(
        IReadOnlyList<HealthPermissionDto> permissions,
        bool canRequestBackgroundRead,
        CancellationToken cancellationToken)
    {
        return Task.FromResult(new PermissionAnswer());
    }

    public void EnsureBackgroundReadDeclared()
    {
    }

    public bool OpenPermissionSettings()
    {
        return false;
    }

    public Task<bool> RequestRoutePermissionAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(false);
    }

    public Task<WorkoutCapabilities> GetCapabilitiesAsync()
    {
        return Task.FromResult(new WorkoutCapabilities(new Dictionary<ActivityType, IReadOnlyCollection<WorkoutMetric>>()));
    }

    public Task StartWorkoutAsync(ActivityType activityType, WorkoutOptions options)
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

    public Task<bool> RecoverWorkoutAsync(WorkoutOptions options)
    {
        return Task.FromResult(false);
    }

    public void SendToPhone(byte[] data)
    {
    }

    public void Detach()
    {
    }

    public Task StartAsync(Action<HeartRateSample> received)
    {
        throw new PlatformNotSupportedException("The heart rate needs a watch's health sensors.");
    }

    public Task StopAsync()
    {
        return Task.CompletedTask;
    }

    public Task StartInBackgroundAsync(Func<IReadOnlyList<HeartRateSample>, Task> received)
    {
        return Task.CompletedTask;
    }
}
