using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Maps;

/// <summary>Adds IMap and IGeocoding to the app.</summary>
public static class MapsServiceCollectionExtensions
{
    /// <summary>Adds IMap and IGeocoding to the app's services, to inject them then.</summary>
    /// <remarks>
    /// <code>
    /// builder.Services.AddMaps();
    /// </code>
    /// </remarks>
    /// <param name="services">The app's services.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddMaps(this IServiceCollection services)
    {
        services.AddSingleton<IGeocoding>(CreateGeocoding);
        services.AddSingleton<IMap>(CreateMap);
        return services;
    }

    private static IGeocoding CreateGeocoding(IServiceProvider services)
    {
#if ANDROID
        return new WearOS.WearOSGeocoding(Android.App.Application.Context);
#else
        // The watchOS build runs .NET for iOS's runtime, which reports iOS; the preview and tests run on a desktop.
        if (OperatingSystem.IsIOS())
        {
            return new AppleGeocoding();
        }

        var watch = services.GetService<ISimulatedWatch>();
        return watch is null
            ? new UnavailableGeocoding()
            : new SimulatedGeocoding(watch, services.GetRequiredService<IConnectivity>());
#endif
    }

    private static IMap CreateMap(IServiceProvider services)
    {
#if ANDROID
        return new WearOSMap(services.GetRequiredService<ILauncher>());
#else
        return OperatingSystem.IsIOS()
            ? new AppleMap(services.GetRequiredService<IGeocoding>(), services.GetRequiredService<ILogger<AppleMap>>())
            : new SimulatedMap(services.GetRequiredService<ILogger<SimulatedMap>>());
#endif
    }
}
