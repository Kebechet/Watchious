using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Watchious.Essentials;

public sealed class OAuthSignInOptions
{
    public string ClientId { get; set; } = "";

    // Only for servers that want one from every client, as Google does. Anyone can read it out of the app.
    public string? ClientSecret { get; set; }

    // The server's device_authorization_endpoint in https://<server>/.well-known/openid-configuration. Not needed when the
    // tokens come from the phone.
    public Uri? DeviceAuthorizationEndpoint { get; set; }

    // The token_endpoint there.
    public Uri? TokenEndpoint { get; set; }

    // Separated by spaces, such as "openid offline_access".
    public string Scope { get; set; } = "";

    // What the server wants besides when it gives a code, such as Auth0's "audience".
    public Dictionary<string, string> Parameters { get; } = [];
}

public static class OAuthSignInServiceCollectionExtensions
{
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
            provider.GetRequiredService<WatchEvents>(),
            provider.GetService<TimeProvider>() ?? TimeProvider.System));
        return services;
    }
}
