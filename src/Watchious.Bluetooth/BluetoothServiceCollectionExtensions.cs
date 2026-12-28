using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Bluetooth;

/// <summary>Adds IBluetooth to the app.</summary>
public static class BluetoothServiceCollectionExtensions
{
    /// <summary>Adds IBluetooth to the app's services, to inject it then.</summary>
    /// <remarks>
    /// <code>
    /// builder.Services.AddBluetooth();
    /// </code>
    /// The project declares the usage description Bluetooth; the build fails without it (WATCHIOUS012).
    /// </remarks>
    /// <param name="services">The app's services.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddBluetooth(this IServiceCollection services)
    {
        return services.AddSingleton<IBluetooth>(provider => new BluetoothService(
            CreateBackend(provider),
            provider.GetRequiredService<IPermissions>(),
            provider.GetRequiredService<WatchEvents>()));
    }

    private static IBluetoothBackend CreateBackend(IServiceProvider services)
    {
#if ANDROID
        return new WearOS.AndroidBluetooth(services.GetRequiredService<ILogger<WearOS.AndroidBluetooth>>());
#else
        // The watchOS build runs .NET for iOS's runtime, which reports iOS; the preview and tests run on a desktop.
        if (OperatingSystem.IsIOS())
        {
            return new CoreBluetoothBackend(services.GetRequiredService<ILogger<CoreBluetoothBackend>>());
        }

        var watch = services.GetService<ISimulatedWatch>();
        return watch is null ? new UnavailableBluetooth() : new SimulatedBluetooth(watch);
#endif
    }
}
