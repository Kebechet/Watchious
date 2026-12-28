using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.InAppBilling;

/// <summary>Adds IInAppBilling to the app.</summary>
public static class InAppBillingServiceCollectionExtensions
{
    /// <summary>Adds IInAppBilling to the app's services, to inject it then.</summary>
    /// <remarks>
    /// <code>
    /// builder.Services.AddInAppBilling(simulatedProducts:
    /// [
    ///     new Product { Id = "premium", Name = "Premium", Price = 4.99m, CurrencyCode = "EUR", FormattedPrice = "€4.99" },
    /// ]);
    /// </code>
    /// </remarks>
    /// <param name="services">The app's services.</param>
    /// <param name="simulatedProducts">
    /// What the preview, live mode and the app's tests sell instead of the store's products, which they can't read. A watch ignores them.
    /// </param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddInAppBilling(this IServiceCollection services, IReadOnlyList<Product>? simulatedProducts = null)
    {
        return services.AddSingleton<IInAppBilling>(provider => new InAppBillingService(
            CreateStore(provider, simulatedProducts ?? []),
            provider.GetRequiredService<IAppLifecycle>(),
            provider.GetRequiredService<WatchEvents>(),
            provider.GetRequiredService<ILogger<InAppBillingService>>()));
    }

    private static IStore CreateStore(IServiceProvider services, IReadOnlyList<Product> simulatedProducts)
    {
#if ANDROID
        return new WearOS.PlayStore(services.GetRequiredService<IAppActivity>(), services.GetRequiredService<ILogger<WearOS.PlayStore>>());
#else
        // The watchOS build runs .NET for iOS's runtime, which reports iOS; the preview and tests run on a desktop.
        if (OperatingSystem.IsIOS())
        {
            return new AppleStore();
        }

        var watch = services.GetService<ISimulatedWatch>();
        return watch is null ? new UnavailableStore() : new SimulatedStore(watch, simulatedProducts);
#endif
    }
}
