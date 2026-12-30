using System.Diagnostics.CodeAnalysis;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Health;

/// <summary>What the app tells about its workouts.</summary>
public sealed class WatchiousHealthOptions
{
    /// <summary>
    /// The page that a tap on a running workout's icon on the Wear OS watch face opens, such as Routes.Workout(). Without one
    /// it opens the app as the user left it, as watchOS always does.
    /// </summary>
    public string? WorkoutRoute { get; set; }

    /// <summary>The workouts that the app offers.</summary>
    /// <remarks>
    /// RequestPermissions for HealthDataType.ExerciseSession asks an Apple Watch's user for what those measure; without it for
    /// what any workout does, which is nine kinds of distance on top.
    /// </remarks>
    public IReadOnlyCollection<ActivityType>? ActivityTypes { get; set; }
}

/// <summary>Adds IHealthService and the app's handlers to the app.</summary>
public static class HealthServiceCollectionExtensions
{
    /// <summary>Adds IHealthService to the app's services, to inject it then.</summary>
    /// <remarks>
    /// <code>
    /// builder.Services.AddWatchiousHealth();
    /// </code>
    /// For watchOS the project declares the entitlement HealthKit and the usage descriptions HealthRead and HealthWrite; the
    /// build fails without them (WATCHIOUS012).
    /// </remarks>
    /// <param name="services">The app's services.</param>
    /// <param name="configure">Tells about the app's workouts.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddWatchiousHealth(this IServiceCollection services, Action<WatchiousHealthOptions>? configure = null)
    {
        var options = new WatchiousHealthOptions();
        configure?.Invoke(options);
        services.AddSingleton(provider => new HealthBackendHolder(CreateBackend(provider, options)));
        services.AddSingleton<IHealthService>(provider =>
        {
            var backend = provider.GetRequiredService<HealthBackendHolder>().Backend;
            var events = provider.GetRequiredService<WatchEvents>();
            var lifecycle = provider.GetRequiredService<IAppLifecycle>();
            var timeProvider = provider.GetService<TimeProvider>();
            return new HealthService(
                backend,
                events,
                backend.KeepsWorkouts ? EndedWorkouts.InAppData(provider, events) : new EndedWorkouts(provider, events),
                new HeartRateService(backend, lifecycle, events, provider),
                new DailyTotalsService(backend, lifecycle, events, timeProvider),
                backend.KeepsWorkouts ? FileWorkoutStore.InAppData() : null,
                backend.KeepsWorkouts ? RouteFiles.InAppData() : null,
                timeProvider,
                provider.GetService<IDeviceInfo>());
        });
        services.AddSingleton<IAppleWorkoutService>(provider => new AppleWorkoutService(
            provider.GetRequiredService<IHealthService>(),
            provider.GetRequiredService<HealthBackendHolder>().Backend,
            provider.GetRequiredService<WatchEvents>(),
            provider.GetService<TimeProvider>()));
        services.AddSingleton<IAppleWorkoutPlanService>(_ => new AppleWorkoutPlanService(CreatePlans()));
        // Started with the app, not when a page first asks for it: a workout that still runs has to be picked up soon, and one
        // that ended while the app was gone waits for its IWorkoutHandler.
        services.AddHostedService<HealthStartup>();
        return services;
    }

    /// <summary>Adds what the app does with each finished workout.</summary>
    /// <typeparam name="THandler">The app's class.</typeparam>
    /// <param name="services">The app's services.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddWorkoutHandler<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler>(this IServiceCollection services)
        where THandler : class, IWorkoutHandler
    {
        return services.AddTransient<IWorkoutHandler, THandler>();
    }

    /// <summary>Adds what the app does with the heart rates that the watch measures through the day.</summary>
    /// <typeparam name="THandler">The app's class.</typeparam>
    /// <param name="services">The app's services.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddHeartRateHandler<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler>(this IServiceCollection services)
        where THandler : class, IHeartRateHandler
    {
        return services.AddTransient<IHeartRateHandler, THandler>();
    }

    private static IAppleWorkoutPlanBackend? CreatePlans()
    {
#if ANDROID
        return null;
#else
        return OperatingSystem.IsIOS() ? new WorkoutKitPlans() : null;
#endif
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
        var permissions = services.GetRequiredService<IPermissions>();
        // The watchOS build runs .NET for iOS's runtime, which reports iOS; the preview and tests run on a desktop.
        if (OperatingSystem.IsIOS())
        {
            return new HealthKitBackend(options.ActivityTypes, permissions, services.GetRequiredService<ILogger<HealthKitBackend>>());
        }

        var watch = services.GetService<ISimulatedWatch>();
        return watch is null
            ? new UnavailableHealthBackend()
            : new SimulatedHealthBackend(watch, permissions, services.GetRequiredService<IAppInfo>(), services.GetRequiredService<ILogger<SimulatedHealthBackend>>());
#endif
    }
}

// One backend for the services. HealthService disposes it, once the watch has ended the workout, so the container must not know it.
internal sealed record HealthBackendHolder(IHealthBackend Backend);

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

// Where no health sensors exist, such as in a test on a computer.
internal sealed class UnavailableHealthBackend : IHealthBackend, IHeartRateBackend, IDailyTotalsBackend
{
    public bool IsSupported => false;

    public bool KeepsWorkouts => false;

    public string PlatformName => "this computer";

    public IReadOnlyCollection<HealthDataType> SupportedDataTypes { get; } = HealthDataTypes.All;

    public HealthDataSdk DataSdk => HealthDataSdk.Unknown;

    public string? DataOrigin => null;

    public IHeartRateBackend HeartRate => this;

    public IDailyTotalsBackend Today => this;

    public IHealthRecordsBackend? Records => null;

    public IAppleWorkoutBackend? AppleWorkouts => null;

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

    public Task StartWorkoutAsync(string workoutId, ActivityType activityType, WorkoutOptions options)
    {
        throw new PlatformNotSupportedException("Workouts need a watch's health sensors.");
    }

    public Task<LapSummary?> MarkLapAsync()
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

    public Task StartAsync(Action<MeasuredHeartRate> received)
    {
        throw new PlatformNotSupportedException("The heart rate needs a watch's health sensors.");
    }

    public Task StopAsync()
    {
        return Task.CompletedTask;
    }

    public Task StartInBackgroundAsync(Func<IReadOnlyList<MeasuredHeartRate>, Task> received)
    {
        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<DailyTotal>> GetSupportedAsync()
    {
        return Task.FromResult<IReadOnlyCollection<DailyTotal>>([]);
    }

    public Task<bool> RequestPermissionAsync(IReadOnlyCollection<DailyTotal> totals, CancellationToken cancellationToken)
    {
        return Task.FromResult(false);
    }

    public Task StartAsync(IReadOnlyCollection<DailyTotal> totals, Action<DailyTotalsReading> received)
    {
        throw new PlatformNotSupportedException("The daily totals need a watch's health sensors.");
    }
}
