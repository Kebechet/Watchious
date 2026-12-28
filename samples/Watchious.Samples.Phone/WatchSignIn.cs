using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Watchious.Samples.Phone;

// Gets tokens for the watch, which shows the account on its Account page without any typing there. The user signs in in the phone's
// browser (OAuth's authorization code with PKCE); one who has done so before only confirms. This app doesn't keep the tokens: a
// refresh token works on one device only. The server is the same as the watch's (samples/Watchious.Samples.Counter/Account.cs),
// and so are its users, alice and bob.
public static class WatchSignIn
{
    public const string CallbackScheme = "watchious-phone";

    private const string Server = "https://demo.duendesoftware.com";
    private const string ClientId = "interactive.public";
    private const string Callback = $"{CallbackScheme}://signed-in";

    // As the watch reads it with OAuthTokens.JsonTypeInfo.
    public static async Task<string> GetTokensAsync()
    {
        var verifier = CreateSecret();
        var state = CreateSecret();
        var page = $"{Server}/connect/authorize?response_type=code&client_id={ClientId}&redirect_uri={Uri.EscapeDataString(Callback)}"
            + $"&scope={Uri.EscapeDataString("openid profile offline_access")}&state={state}"
            + $"&code_challenge={ToBase64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))}&code_challenge_method=S256";
        var answer = await WebAuthenticator.Default.AuthenticateAsync(new Uri(page), new Uri(Callback));
        if (answer.Properties.GetValueOrDefault("state") != state)
        {
            throw new InvalidOperationException("The answer belongs to another sign-in.");
        }

        using var client = new HttpClient();
        using var response = await client.PostAsync($"{Server}/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = ClientId,
            ["code"] = answer.Properties["code"],
            ["redirect_uri"] = Callback,
            ["code_verifier"] = verifier,
        }));
        response.EnsureSuccessStatusCode();
        using var tokens = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return JsonSerializer.Serialize(new
        {
            // The watch has another one of its own, which can't renew these tokens.
            ClientId,
            AccessToken = tokens.RootElement.GetProperty("access_token").GetString(),
            RefreshToken = tokens.RootElement.GetProperty("refresh_token").GetString(),
            ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(tokens.RootElement.GetProperty("expires_in").GetInt32()),
        });
    }

    private static string CreateSecret()
    {
        return ToBase64Url(RandomNumberGenerator.GetBytes(32));
    }

    private static string ToBase64Url(byte[] bytes)
    {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
