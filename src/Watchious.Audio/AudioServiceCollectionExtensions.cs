using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Audio;

/// <summary>Adds IAudioManager to the app.</summary>
public static class AudioServiceCollectionExtensions
{
    /// <summary>Adds IAudioManager to the app's services, to inject it then.</summary>
    /// <remarks>
    /// <code>
    /// builder.Services.AddAudio();
    /// </code>
    /// An app that records declares the usage description Microphone; the analyzer warns without it (WATCHIOUS013).
    /// </remarks>
    /// <param name="services">The app's services.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddAudio(this IServiceCollection services)
    {
        return services.AddSingleton<IAudioManager>(provider => new AudioManager(
            CreateBackend(provider),
            provider.GetRequiredService<IPermissions>(),
            provider.GetRequiredService<IFileSystem>(),
            provider.GetRequiredService<IAppLifecycle>(),
            provider.GetRequiredService<WatchEvents>(),
            provider.GetRequiredService<ILogger<AudioManager>>()));
    }

    private static IAudioBackend CreateBackend(IServiceProvider services)
    {
#if ANDROID
        return new WearOS.AndroidAudio(services.GetService<IBackgroundRecording>(), services.GetRequiredService<ILogger<WearOS.AndroidAudio>>());
#else
        // The watchOS build runs .NET for iOS's runtime, which reports iOS; the preview and tests run on a desktop.
        if (OperatingSystem.IsIOS())
        {
            return new AppleAudio(services.GetRequiredService<ILogger<AppleAudio>>());
        }

        var watch = services.GetService<ISimulatedWatch>();
        return watch is null ? new UnavailableAudio() : new SimulatedAudio(watch, services.GetRequiredService<ILogger<SimulatedAudio>>());
#endif
    }
}
