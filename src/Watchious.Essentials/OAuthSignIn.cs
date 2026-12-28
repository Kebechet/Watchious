using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Watchious.Essentials;

internal sealed class OAuthSignIn(
    OAuthSignInOptions options,
    HttpClient http,
    ISecureStorage storage,
    IWebAuthenticator web,
    WatchEvents events,
    TimeProvider time) : IOAuthSignIn, IDisposable
{
    private const string StorageKey = "watchious_oauth_tokens";
    private const string DeviceCodeGrant = "urn:ietf:params:oauth:grant-type:device_code";

    private static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LongestRetryInterval = TimeSpan.FromSeconds(40);

    // A token that expires on its way to the server is of no use.
    private static readonly TimeSpan ExpiryMargin = TimeSpan.FromMinutes(1);

    // Two pages that need a new access token at once must not both use the refresh token: many servers take each only once.
    private readonly SemaphoreSlim _tokensLock = new(1, 1);

    public event EventHandler? SignedInChanged;

    public void Dispose()
    {
        http.Dispose();
        _tokensLock.Dispose();
    }

    // https://www.rfc-editor.org/rfc/rfc7636
    public async Task<SignInResult> SignInWithBrowserAsync(CancellationToken cancellationToken = default)
    {
        var endpoint = options.AuthorizationEndpoint
            ?? throw new InvalidOperationException($"The sign-in page needs {nameof(OAuthSignInOptions)}.{nameof(OAuthSignInOptions.AuthorizationEndpoint)}.");
        var clientId = options.BrowserClientId ?? options.ClientId;
        var callback = web.GetCallbackUrl(options.AppleCallbackUrl);
        var verifier = CreateSecret();
        var state = CreateSecret();
        var query = new Dictionary<string, string>(options.Parameters)
        {
            ["response_type"] = "code",
            ["client_id"] = clientId,
            ["redirect_uri"] = callback.OriginalString,
            ["state"] = state,
            ["code_challenge"] = ToBase64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            ["code_challenge_method"] = "S256",
        };
        if (options.Scope.Length > 0)
        {
            query["scope"] = options.Scope;
        }

        WebAuthenticatorResult result;
        try
        {
            result = await web.AuthenticateAsync(QueryText.Append(endpoint, query), callback, cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SignInResult.Cancelled;
        }

        var error = result.Get("error");
        if (error == "access_denied")
        {
            return SignInResult.Denied;
        }

        if (error is not null)
        {
            throw new OAuthException(error, result.Get("error_description"));
        }

        if (result.Get("state") != state)
        {
            throw new OAuthException("invalid_response", "The answer belongs to another sign-in.");
        }

        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = result.Get("code") ?? throw Missing("code"),
            ["redirect_uri"] = callback.OriginalString,
            ["code_verifier"] = verifier,
        };
        using var answer = await PostAsync(options.TokenEndpoint!, form, cancellationToken, clientId);
        ThrowIfError(answer);
        await SignInAsync(ReadTokens(answer, refreshToken: null) with { ClientId = options.BrowserClientId });
        return SignInResult.SignedIn;
    }

    public async Task<SignInCode> RequestCodeAsync(CancellationToken cancellationToken = default)
    {
        var endpoint = options.DeviceAuthorizationEndpoint
            ?? throw new InvalidOperationException($"A sign-in code needs {nameof(OAuthSignInOptions)}.{nameof(OAuthSignInOptions.DeviceAuthorizationEndpoint)}.");
        var form = new Dictionary<string, string>(options.Parameters);
        if (options.Scope.Length > 0)
        {
            form["scope"] = options.Scope;
        }

        using var answer = await PostAsync(endpoint, form, cancellationToken);
        ThrowIfError(answer);

        // Google calls it verification_url: https://developers.google.com/identity/protocols/oauth2/limited-input-device
        var page = answer.GetString("verification_uri") ?? answer.GetString("verification_url") ?? throw Missing("verification_uri");
        var pageWithCode = answer.GetString("verification_uri_complete");
        return new SignInCode(
            answer.GetString("device_code") ?? throw Missing("device_code"),
            answer.GetString("user_code") ?? throw Missing("user_code"),
            new Uri(page),
            pageWithCode is null ? null : new Uri(pageWithCode),
            time.GetUtcNow() + (answer.GetSeconds("expires_in") ?? throw Missing("expires_in")),
            answer.GetSeconds("interval") ?? DefaultInterval);
    }

    public async Task<SignInResult> WaitForUserAsync(SignInCode code, CancellationToken cancellationToken = default)
    {
        var form = new Dictionary<string, string> { ["grant_type"] = DeviceCodeGrant, ["device_code"] = code.DeviceCode };
        var interval = code.Interval;
        var retryInterval = interval;
        while (true)
        {
            await Task.Delay(retryInterval, time, cancellationToken);
            if (time.GetUtcNow() >= code.ExpiresAt)
            {
                return SignInResult.Expired;
            }

            OAuthAnswer answer;
            try
            {
                answer = await PostAsync(options.TokenEndpoint!, form, cancellationToken);
            }
            catch (HttpRequestException)
            {
                // https://www.rfc-editor.org/rfc/rfc8628#section-3.5 asks for longer and longer pauses.
                retryInterval = TimeSpan.FromTicks(Math.Min(retryInterval.Ticks * 2, Math.Max(interval.Ticks, LongestRetryInterval.Ticks)));
                continue;
            }

            using (answer)
            {
                switch (answer.Error)
                {
                    case null:
                        await SignInAsync(ReadTokens(answer, refreshToken: null));
                        return SignInResult.SignedIn;
                    case "authorization_pending":
                        break;
                    case "slow_down":
                        interval += TimeSpan.FromSeconds(5);
                        break;
                    // The second one is Microsoft's: https://learn.microsoft.com/entra/identity-platform/v2-oauth2-device-code
                    case "access_denied" or "authorization_declined":
                        return SignInResult.Denied;
                    case "expired_token":
                        return SignInResult.Expired;
                    default:
                        ThrowIfError(answer);
                        break;
                }
            }

            retryInterval = interval;
        }
    }

    public async Task SignInAsync(OAuthTokens tokens)
    {
        await _tokensLock.WaitAsync();
        try
        {
            await SaveAsync(tokens);
        }
        finally
        {
            _tokensLock.Release();
        }

        events.Raise(SignedInChanged, this);
    }

    public async Task<OAuthTokens?> GetTokensAsync(CancellationToken cancellationToken = default)
    {
        OAuthTokens? tokens;
        await _tokensLock.WaitAsync(cancellationToken);
        try
        {
            tokens = await LoadAsync();
            if (tokens is null || tokens.ExpiresAt is null || tokens.ExpiresAt.Value - ExpiryMargin > time.GetUtcNow())
            {
                return tokens;
            }

            tokens = await RenewAsync(tokens);
            if (tokens is null)
            {
                storage.Remove(StorageKey);
            }
            else
            {
                await SaveAsync(tokens);
            }
        }
        finally
        {
            _tokensLock.Release();
        }

        if (tokens is null)
        {
            events.Raise(SignedInChanged, this);
        }

        return tokens;
    }

    public async Task SignOutAsync()
    {
        bool wasSignedIn;
        await _tokensLock.WaitAsync();
        try
        {
            wasSignedIn = storage.Remove(StorageKey);
        }
        finally
        {
            _tokensLock.Release();
        }

        if (wasSignedIn)
        {
            events.Raise(SignedInChanged, this);
        }
    }

    // Takes no cancellation: the server may have used the refresh token up already when the caller gives up, and the new one
    // would be lost with the answer. Null when the server doesn't take the refresh token any more.
    private async Task<OAuthTokens?> RenewAsync(OAuthTokens tokens)
    {
        if (tokens.RefreshToken is null)
        {
            return null;
        }

        var form = new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["refresh_token"] = tokens.RefreshToken };
        using var answer = await PostAsync(options.TokenEndpoint!, form, CancellationToken.None, tokens.ClientId);
        if (answer.Error == "invalid_grant")
        {
            return null;
        }

        ThrowIfError(answer);
        return ReadTokens(answer, tokens.RefreshToken) with
        {
            IdToken = answer.GetString("id_token") ?? tokens.IdToken,
            ClientId = tokens.ClientId,
        };
    }

    private OAuthTokens ReadTokens(OAuthAnswer answer, string? refreshToken)
    {
        return new OAuthTokens(
            answer.GetString("access_token") ?? throw Missing("access_token"),
            answer.GetString("refresh_token") ?? refreshToken,
            time.GetUtcNow() + answer.GetSeconds("expires_in"),
            answer.GetString("id_token"));
    }

    private async Task<OAuthTokens?> LoadAsync()
    {
        var json = await storage.GetAsync(StorageKey);
        return json is null ? null : JsonSerializer.Deserialize(json, OAuthTokens.JsonTypeInfo);
    }

    private Task SaveAsync(OAuthTokens tokens)
    {
        return storage.SetAsync(StorageKey, JsonSerializer.Serialize(tokens, OAuthTokens.JsonTypeInfo));
    }

    // Throws HttpRequestException when nothing that OAuth knows came back: no connection, no answer in time, or a gateway's page.
    private async Task<OAuthAnswer> PostAsync(
        Uri endpoint, Dictionary<string, string> form, CancellationToken cancellationToken, string? clientId = null)
    {
        form["client_id"] = clientId ?? options.ClientId;
        if (options.ClientSecret is not null && form["client_id"] == options.ClientId)
        {
            form["client_secret"] = options.ClientSecret;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new FormUrlEncodedContent(form) };

        // GitHub answers with a form otherwise.
        request.Headers.Accept.Add(new("application/json"));
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            var answer = new OAuthAnswer(JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken)));
            if (response.IsSuccessStatusCode || answer.Error is not null)
            {
                return answer;
            }

            answer.Dispose();
            throw new HttpRequestException($"{endpoint} answered with status {(int)response.StatusCode}.", null, response.StatusCode);
        }
        // An OperationCanceledException that isn't the caller's is HttpClient's timeout.
        catch (Exception exception) when (exception is IOException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new HttpRequestException($"{endpoint} gave no OAuth answer.", exception);
        }
    }

    private static string CreateSecret()
    {
        return ToBase64Url(RandomNumberGenerator.GetBytes(32));
    }

    private static string ToBase64Url(byte[] bytes)
    {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static void ThrowIfError(OAuthAnswer answer)
    {
        if (answer.Error is not null)
        {
            throw new OAuthException(answer.Error, answer.GetString("error_description"));
        }
    }

    private static OAuthException Missing(string name)
    {
        return new OAuthException("invalid_response", $"There is no {name} in the answer.");
    }

    // An error can come with any status: GitHub's come with 200, Google's with 403 and 428.
    private sealed class OAuthAnswer(JsonDocument json) : IDisposable
    {
        public string? Error => GetString("error");

        public string? GetString(string name)
        {
            return json.RootElement.ValueKind == JsonValueKind.Object
                && json.RootElement.TryGetProperty(name, out var value)
                && value.ValueKind == JsonValueKind.String
                    ? value.GetString()
                    : null;
        }

        public TimeSpan? GetSeconds(string name)
        {
            return json.RootElement.ValueKind == JsonValueKind.Object
                && json.RootElement.TryGetProperty(name, out var value)
                && value.ValueKind == JsonValueKind.Number
                    ? TimeSpan.FromSeconds(value.GetDouble())
                    : null;
        }

        public void Dispose()
        {
            json.Dispose();
        }
    }
}
