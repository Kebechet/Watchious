using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Media;

/// <summary>Adds IMediaPlayer to the app.</summary>
public static class MediaServiceCollectionExtensions
{
    /// <summary>Adds IMediaPlayer to the app's services, to inject it then.</summary>
    /// <remarks>
    /// <code>
    /// builder.Services.AddMediaPlayer();
    /// </code>
    /// </remarks>
    /// <param name="services">The app's services.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddMediaPlayer(this IServiceCollection services)
    {
        return services.AddSingleton<IMediaPlayer>(provider => new MediaPlayer(
            CreateBackend(provider),
            provider.GetRequiredService<WatchEvents>(),
            provider.GetService<ISimulatedWatch>()?.Clock ?? provider.GetService<TimeProvider>() ?? TimeProvider.System,
            provider.GetRequiredService<ILogger<MediaPlayer>>()));
    }

    private static IMediaBackend CreateBackend(IServiceProvider services)
    {
#if ANDROID
        return new WearOS.AndroidMedia();
#else
        // The watchOS build runs .NET for iOS's runtime, which reports iOS; the preview and tests run on a desktop.
        if (OperatingSystem.IsIOS())
        {
            return new AppleMedia(services.GetRequiredService<ILogger<AppleMedia>>());
        }

        var watch = services.GetService<ISimulatedWatch>();
        return watch is null ? new UnavailableMedia() : new SimulatedMedia(watch, services.GetRequiredService<ILogger<SimulatedMedia>>());
#endif
    }
}
