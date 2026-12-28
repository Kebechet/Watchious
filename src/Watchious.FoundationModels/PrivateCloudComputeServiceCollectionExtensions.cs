using Microsoft.Extensions.DependencyInjection;

namespace Watchious.FoundationModels;

/// <summary>Adds IPrivateCloudCompute to the app.</summary>
public static class PrivateCloudComputeServiceCollectionExtensions
{
    /// <summary>Adds IPrivateCloudCompute to the app's services, to inject it then.</summary>
    /// <remarks>
    /// <code>
    /// builder.Services.AddPrivateCloudCompute();
    /// builder.Services.AddChatClient(services => services.GetRequiredService&lt;IPrivateCloudCompute&gt;().CreateChatClient());
    /// </code>
    /// The project declares the entitlement PrivateCloudCompute; the build warns without it (WATCHIOUS013).
    /// </remarks>
    /// <param name="services">The app's services.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddPrivateCloudCompute(this IServiceCollection services)
    {
        return services.AddSingleton<IPrivateCloudCompute>(_ => new PrivateCloudCompute(CreateBackend()));
    }

    private static IModelBackend CreateBackend()
    {
        // The watchOS build runs .NET for iOS's runtime, which reports iOS; the preview and tests run on a desktop.
        return OperatingSystem.IsIOS() ? new AppleModel() : new UnavailableModel();
    }
}
