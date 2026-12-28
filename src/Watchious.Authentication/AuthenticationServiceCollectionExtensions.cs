using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;

namespace Watchious.Authentication;

/// <summary>Adds the watch's own ways to sign in to the app.</summary>
public static class AuthenticationServiceCollectionExtensions
{
    /// <summary>Adds IAppleSignInAuthenticator to the app's services, to inject it then.</summary>
    /// <remarks>
    /// The preview of an Apple Watch, live mode on one and the app's tests ask in a dialog and sign in a made-up user.
    /// </remarks>
    /// <param name="services">The app's services.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddAppleSignIn(this IServiceCollection services)
    {
        return services.AddSingleton<IAppleSignInAuthenticator>(provider =>
            new AppleSignInAuthenticator(CreateAppleAccount(provider), provider.GetRequiredService<WatchEvents>()));
    }

    /// <summary>Adds ICredentialManager to the app's services, to inject it then.</summary>
    /// <remarks>
    /// <code>
    /// builder.Services.AddCredentialManager(simulatedCredentials: [new PasswordCredential("sam@example.com", "secret")]);
    /// </code>
    /// </remarks>
    /// <param name="services">The app's services.</param>
    /// <param name="simulatedCredentials">
    /// What the user has saved in the preview, in live mode and in the app's tests. A watch ignores them.
    /// </param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddCredentialManager(
        this IServiceCollection services, IReadOnlyList<SavedCredential>? simulatedCredentials = null)
    {
        return services.AddSingleton(provider => CreateCredentialManager(provider, simulatedCredentials ?? []));
    }

    private static IAppleAccount? CreateAppleAccount(IServiceProvider services)
    {
#if ANDROID
        return null;
#else
        // The watchOS build runs .NET for iOS's runtime, which reports iOS; the preview and tests run on a desktop.
        if (OperatingSystem.IsIOS())
        {
            return new AppleAccount();
        }

        var watch = services.GetService<ISimulatedWatch>();
        return watch is not null && watch.IsAppleWatch ? new SimulatedAppleAccount(watch) : null;
#endif
    }

    private static ICredentialManager CreateCredentialManager(IServiceProvider services, IReadOnlyList<SavedCredential> simulatedCredentials)
    {
#if ANDROID
        return new WearOS.WearOSCredentialManager(services.GetRequiredService<IAppActivity>());
#else
        var watch = services.GetService<ISimulatedWatch>();
        return watch is not null && !watch.IsAppleWatch ? new SimulatedCredentialManager(watch, simulatedCredentials) : new UnavailableCredentialManager();
#endif
    }
}
