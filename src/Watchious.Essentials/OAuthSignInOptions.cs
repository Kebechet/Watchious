using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Watchious.Essentials;

/// <summary>Where and as what the app signs in.</summary>
public sealed class OAuthSignInOptions
{
    /// <summary>The app's id at the server.</summary>
    public string ClientId { get; set; } = "";

    /// <summary>
    /// The app's secret at the server. Only for servers that want one from every client, as Google does. Anyone can read it out
    /// of the app.
    /// </summary>
    public string? ClientSecret { get; set; }

    /// <summary>The app's id for SignInWithBrowserAsync, at a server that has another one for each way. Null: ClientId.</summary>
    /// <remarks>Such an id is used without the ClientSecret.</remarks>
    public string? BrowserClientId { get; set; }

    /// <summary>The server's sign-in page, for SignInWithBrowserAsync.</summary>
    /// <remarks>The authorization_endpoint in the server's /.well-known/openid-configuration.</remarks>
    public Uri? AuthorizationEndpoint { get; set; }

    /// <summary>
    /// Where the server sends the user back on an Apple Watch, for a server that wants an address of its own. Null: &lt;bundle
    /// id&gt;:/signed-in.
    /// </summary>
    /// <remarks>Wear OS has a fixed one: IWebAuthenticator.GetCallbackUrl.</remarks>
    public Uri? AppleCallbackUrl { get; set; }

    /// <summary>Where the app gets a code for the user.</summary>
    /// <remarks>
    /// The device_authorization_endpoint in the server's /.well-known/openid-configuration. Only for RequestCodeAsync.
    /// </remarks>
    public Uri? DeviceAuthorizationEndpoint { get; set; }

    /// <summary>Where the app gets its tokens.</summary>
    /// <remarks>The token_endpoint in the server's /.well-known/openid-configuration.</remarks>
    public Uri? TokenEndpoint { get; set; }

    /// <summary>What the app may do, separated by spaces, such as "openid offline_access".</summary>
    public string Scope { get; set; } = "";

    /// <summary>What the server wants besides when it gives a code or shows its page, such as Auth0's "audience".</summary>
    public Dictionary<string, string> Parameters { get; } = [];
}

/// <summary>Adds IOAuthSignIn to the app.</summary>
public static class OAuthSignInServiceCollectionExtensions
{
    /// <summary>Adds IOAuthSignIn to the app's services.</summary>
    /// <param name="services">The app's services.</param>
    /// <param name="configure">Sets the ClientId, the TokenEndpoint and what else the server needs.</param>
    /// <returns>The same services.</returns>
    /// <exception cref="InvalidOperationException">The ClientId or the TokenEndpoint is missing.</exception>
    public static IServiceCollection AddOAuthSignIn(this IServiceCollection services, Action<OAuthSignInOptions> configure)
    {
        var options = new OAuthSignInOptions();
        configure(options);
        if (options.ClientId.Length == 0 || options.TokenEndpoint is null)
        {
            throw new InvalidOperationException($"{nameof(AddOAuthSignIn)} needs a {nameof(options.ClientId)} and a {nameof(options.TokenEndpoint)}.");
        }

        services.TryAddSingleton<IOAuthSignIn>(provider => new OAuthSignIn(
            options,
            new HttpClient { Timeout = TimeSpan.FromSeconds(30) },
            provider.GetRequiredService<ISecureStorage>(),
            provider.GetRequiredService<IWebAuthenticator>(),
            provider.GetRequiredService<WatchEvents>(),
            provider.GetService<TimeProvider>() ?? TimeProvider.System));
        return services;
    }
}
