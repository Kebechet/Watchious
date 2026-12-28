using System.Net.Http.Headers;
using System.Text.Json;
using Watchious.Essentials;
using Watchious.Messaging;

namespace Watchious.Samples.Counter;

// The account of the Account page. The server is Duende's public demo of its sign-in server, whose users are alice and bob, with
// their names as passwords: https://demo.duendesoftware.com
public static class Account
{
    private const string Server = "https://demo.duendesoftware.com";

    public static void Configure(OAuthSignInOptions options)
    {
        options.ClientId = "device";
        // The demo server has another client for each way.
        options.BrowserClientId = "interactive.public";
        options.Scope = "openid profile offline_access";
        options.AuthorizationEndpoint = new Uri($"{Server}/connect/authorize");
        options.DeviceAuthorizationEndpoint = new Uri($"{Server}/connect/deviceauthorization");
        options.TokenEndpoint = new Uri($"{Server}/connect/token");
    }

    public static async Task<string> GetNameAsync(OAuthTokens tokens, CancellationToken cancellationToken)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        using var user = JsonDocument.Parse(await client.GetStringAsync($"{Server}/connect/userinfo", cancellationToken));
        return user.RootElement.GetProperty("name").GetString()!;
    }
}

// The phone sample's "Sign the watch in" sends tokens.
public sealed class AccountFromPhone(IOAuthSignIn signIn) : IPhoneMessageHandler
{
    public Task OnUserInfoReceivedAsync(IReadOnlyDictionary<string, string> userInfo, CancellationToken cancellationToken)
    {
        return userInfo.TryGetPayload(OAuthTokens.JsonTypeInfo, out var tokens) ? signIn.SignInAsync(tokens) : Task.CompletedTask;
    }
}
