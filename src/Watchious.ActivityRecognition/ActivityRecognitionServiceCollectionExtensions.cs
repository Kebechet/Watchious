using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.ActivityRecognition;

/// <summary>Adds IActivityRecognition to the app.</summary>
public static class ActivityRecognitionServiceCollectionExtensions
{
    /// <summary>Adds IActivityRecognition to the app's services, to inject it then.</summary>
    /// <remarks>
    /// <code>
    /// builder.Services.AddActivityRecognition();
    /// </code>
    /// The project declares the usage description Motion; the build fails without it (WATCHIOUS012).
    /// </remarks>
    /// <param name="services">The app's services.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddActivityRecognition(this IServiceCollection services)
    {
        return services.AddSingleton<IActivityRecognition>(provider => new ActivityRecognitionService(
            CreateBackend(provider),
            provider.GetRequiredService<IPermissions>(),
            provider.GetRequiredService<WatchEvents>()));
    }

    private static IActivityBackend CreateBackend(IServiceProvider services)
    {
#if ANDROID
        return new WearOS.PlayServicesActivities(services.GetRequiredService<ILogger<WearOS.PlayServicesActivities>>());
#else
        // The watchOS build runs .NET for iOS's runtime, which reports iOS; the preview and tests run on a desktop.
        if (OperatingSystem.IsIOS())
        {
            return new CoreMotionActivities(services.GetRequiredService<ILogger<CoreMotionActivities>>());
        }

        var watch = services.GetService<ISimulatedWatch>();
        return watch is null ? new UnavailableActivities() : new SimulatedActivities(watch);
#endif
    }
}
