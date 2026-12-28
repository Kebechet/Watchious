using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Essentials;
using Watchious.Messaging;
using Watchious.Navigation;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class OAuthSignInTests : IDisposable
{
    private const string CodeAnswer = """
        {"device_code":"secret-1","user_code":"WDJB-MJHT","verification_uri":"https://example.com/device","verification_uri_complete":"https://example.com/device?user_code=WDJB-MJHT","expires_in":300,"interval":5}
        """;
    private const string TokenAnswer = """{"access_token":"access-1","refresh_token":"refresh-1","expires_in":3600,"id_token":"id-1","token_type":"Bearer"}""";
    private const string Pending = """{"error":"authorization_pending"}""";

    private readonly ManualClock _clock = new();
    private readonly FakeServer _server = new();
    private readonly MemorySecureStorage _storage = new();
    private readonly FakeWebAuthenticator _web = new();
    private readonly OAuthSignIn _signIn;

    public OAuthSignInTests()
    {
        _signIn = Create();
    }

    public void Dispose()
    {
        _signIn.Dispose();
    }

    [Fact]
    public async Task RequestCode_SendsClientAndScope_AndReadsTheAnswer()
    {
        // Arrange
        _server.Answer(CodeAnswer);

        // Act
        var code = await _signIn.RequestCodeAsync(TestContext.Current.CancellationToken);

        // Assert
        _server.Requests.ShouldHaveSingleItem().ShouldBe("/device_authorization?audience=api&client_id=watch&scope=openid offline_access");
        _server.LastAccept.ShouldBe("application/json");
        code.UserCode.ShouldBe("WDJB-MJHT");
        code.Page.ShouldBe(new Uri("https://example.com/device"));
        code.PageWithCode.ShouldBe(new Uri("https://example.com/device?user_code=WDJB-MJHT"));
        code.ExpiresAt.ShouldBe(_clock.Start.AddMinutes(5));
        code.Interval.ShouldBe(TimeSpan.FromSeconds(5));
    }

    // https://developers.google.com/identity/protocols/oauth2/limited-input-device
    [Fact]
    public async Task RequestCode_GooglesAnswer_IsRead()
    {
        // Arrange
        _server.Answer("""{"device_code":"4/4","user_code":"GQVQ-JKEC","verification_url":"https://www.google.com/device","expires_in":1800}""");

        // Act
        var code = await _signIn.RequestCodeAsync(TestContext.Current.CancellationToken);

        // Assert
        code.Page.ShouldBe(new Uri("https://www.google.com/device"));
        code.PageWithCode.ShouldBeNull();
        code.Interval.ShouldBe(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task WaitForUser_AsksEveryIntervalUntilTheUserConfirmed()
    {
        // Arrange
        var changes = CountChanges();
        var code = await RequestCodeAsync();
        _server.Answer(Pending, HttpStatusCode.BadRequest);
        _server.Answer(Pending, HttpStatusCode.PreconditionRequired);
        _server.Answer(TokenAnswer);

        // Act
        var waiting = _signIn.WaitForUserAsync(code, TestContext.Current.CancellationToken);
        _server.Requests.Count.ShouldBe(1);
        var seconds = await PassTimeUntilAsync(waiting);

        // Assert
        (await waiting).ShouldBe(SignInResult.SignedIn);
        seconds.ShouldBe([5, 10, 15]);
        _server.Requests[^1].ShouldBe("/token?client_id=watch&device_code=secret-1&grant_type=urn:ietf:params:oauth:grant-type:device_code");
        changes.Count.ShouldBe(1);
        var tokens = await _signIn.GetTokensAsync(TestContext.Current.CancellationToken);
        tokens.ShouldBe(new OAuthTokens("access-1", "refresh-1", _clock.Start.AddSeconds(15 + 3600), "id-1"));
    }

    // https://www.rfc-editor.org/rfc/rfc8628#section-3.5
    [Fact]
    public async Task WaitForUser_SlowDown_AddsFiveSecondsForGood()
    {
        // Arrange
        var code = await RequestCodeAsync();
        _server.Answer("""{"error":"slow_down"}""");
        _server.Answer(Pending);
        _server.Answer(TokenAnswer);

        // Act
        var seconds = await PassTimeUntilAsync(_signIn.WaitForUserAsync(code, TestContext.Current.CancellationToken));

        // Assert
        seconds.ShouldBe([5, 15, 25]);
    }

    [Fact]
    public async Task WaitForUser_WithoutConnection_TriesLessAndLessOften()
    {
        // Arrange
        var code = await RequestCodeAsync();
        _server.Fail(new HttpRequestException("No connection"));
        _server.Fail(new TaskCanceledException("HttpClient's timeout"));
        _server.Answer("<html>Bad gateway</html>", HttpStatusCode.BadGateway);
        _server.Answer("{}", HttpStatusCode.InternalServerError);
        _server.Answer(Pending);
        _server.Answer(TokenAnswer);

        // Act
        var seconds = await PassTimeUntilAsync(_signIn.WaitForUserAsync(code, TestContext.Current.CancellationToken));

        // Assert
        seconds.ShouldBe([5, 15, 35, 75, 115, 120]);
    }

    [Theory]
    [InlineData("access_denied", nameof(SignInResult.Denied))]
    [InlineData("authorization_declined", nameof(SignInResult.Denied))]
    [InlineData("expired_token", nameof(SignInResult.Expired))]
    public async Task WaitForUser_TheServersNo_EndsIt(string error, string expected)
    {
        // Arrange
        var changes = CountChanges();
        var code = await RequestCodeAsync();
        _server.Answer($$"""{"error":"{{error}}"}""", HttpStatusCode.BadRequest);

        // Act
        var waiting = _signIn.WaitForUserAsync(code, TestContext.Current.CancellationToken);
        await PassTimeUntilAsync(waiting);

        // Assert
        (await waiting).ToString().ShouldBe(expected);
        changes.Count.ShouldBe(0);
    }

    [Fact]
    public async Task WaitForUser_CodeExpiredWithoutAConnection_Ends()
    {
        // Arrange
        var code = await RequestCodeAsync();
        for (var i = 0; i < 20; i++)
        {
            _server.Fail(new HttpRequestException("No connection"));
        }

        // Act
        var waiting = _signIn.WaitForUserAsync(code, TestContext.Current.CancellationToken);
        await PassTimeUntilAsync(waiting);

        // Assert
        (await waiting).ShouldBe(SignInResult.Expired);
    }

    [Fact]
    public async Task WaitForUser_AppsMistake_Throws()
    {
        // Arrange
        var code = await RequestCodeAsync();
        _server.Answer("""{"error":"invalid_client","error_description":"Unknown client"}""", HttpStatusCode.Unauthorized);

        // Act
        var waiting = _signIn.WaitForUserAsync(code, TestContext.Current.CancellationToken);
        await PassTimeUntilAsync(waiting);

        // Assert
        var exception = await waiting.ShouldThrowAsync<OAuthException>();
        exception.Error.ShouldBe("invalid_client");
        exception.Message.ShouldContain("Unknown client");
    }

    [Fact]
    public async Task WaitForUser_Cancelled_AsksNoMore()
    {
        // Arrange
        var code = await RequestCodeAsync();
        using var leavingThePage = new CancellationTokenSource();

        // Act
        var waiting = _signIn.WaitForUserAsync(code, leavingThePage.Token);
        await leavingThePage.CancelAsync();

        // Assert
        await waiting.ShouldThrowAsync<OperationCanceledException>();
        _server.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task GetTokens_ExpiredOnes_AreRenewedOnceForAll()
    {
        // Arrange
        await _signIn.SignInAsync(new OAuthTokens("old", "refresh-1", _clock.Start.AddMinutes(10), "id-1"));
        var changes = CountChanges();
        _clock.Advance(TimeSpan.FromMinutes(9.5));
        _server.Answer("""{"access_token":"new","refresh_token":"refresh-2","expires_in":3600}""");

        // Act
        var tokens = await Task.WhenAll(
            _signIn.GetTokensAsync(TestContext.Current.CancellationToken),
            _signIn.GetTokensAsync(TestContext.Current.CancellationToken));

        // Assert
        _server.Requests.ShouldHaveSingleItem().ShouldBe("/token?client_id=watch&grant_type=refresh_token&refresh_token=refresh-1");
        var expected = new OAuthTokens("new", "refresh-2", _clock.GetUtcNow().AddHours(1), "id-1");
        tokens.ShouldBe([expected, expected]);
        changes.Count.ShouldBe(0);

        using var nextStart = Create();
        (await nextStart.GetTokensAsync(TestContext.Current.CancellationToken)).ShouldBe(expected);
    }

    // https://www.rfc-editor.org/rfc/rfc6749#section-6: the server may give no new refresh token.
    [Fact]
    public async Task GetTokens_NoNewRefreshToken_KeepsTheOldOne()
    {
        // Arrange
        await _signIn.SignInAsync(new OAuthTokens("old", "refresh-1", _clock.Start));
        _server.Answer("""{"access_token":"new","expires_in":3600}""");

        // Act
        var tokens = await _signIn.GetTokensAsync(TestContext.Current.CancellationToken);

        // Assert
        tokens!.RefreshToken.ShouldBe("refresh-1");
    }

    [Fact]
    public async Task GetTokens_ServerEndedTheSignIn_SignsOut()
    {
        // Arrange
        await _signIn.SignInAsync(new OAuthTokens("old", "refresh-1", _clock.Start));
        var changes = CountChanges();
        _server.Answer("""{"error":"invalid_grant"}""", HttpStatusCode.BadRequest);

        // Act
        var tokens = await _signIn.GetTokensAsync(TestContext.Current.CancellationToken);

        // Assert
        tokens.ShouldBeNull();
        changes.Count.ShouldBe(1);
        _storage.Values.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetTokens_ExpiredWithoutConnection_ThrowsAndStaysSignedIn()
    {
        // Arrange
        await _signIn.SignInAsync(new OAuthTokens("old", "refresh-1", _clock.Start));
        _server.Fail(new TaskCanceledException("HttpClient's timeout"));

        // Act
        var renewing = async () => await _signIn.GetTokensAsync(TestContext.Current.CancellationToken);

        // Assert
        await renewing.ShouldThrowAsync<HttpRequestException>();
        _storage.Values.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task GetTokens_WithoutExpiry_NeverAsksTheServer()
    {
        // Arrange
        var tokens = new OAuthTokens("forever");
        await _signIn.SignInAsync(tokens);
        _clock.Advance(TimeSpan.FromDays(1000));

        // Act
        var result = await _signIn.GetTokensAsync(TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(tokens);
        _server.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task SignOut_ForgetsTheTokens_AndTellsOnce()
    {
        // Arrange
        await _signIn.SignInAsync(new OAuthTokens("access"));
        var changes = CountChanges();

        // Act
        await _signIn.SignOutAsync();
        await _signIn.SignOutAsync();

        // Assert
        changes.Count.ShouldBe(1);
        (await _signIn.GetTokensAsync(TestContext.Current.CancellationToken)).ShouldBeNull();
    }

    [Fact]
    public void Tokens_FromThePhone_AreReadFromItsPayload()
    {
        // Arrange
        var userInfo = new Dictionary<string, string>
        {
            [PhonePayloadExtensions.PayloadKey] = """{"AccessToken":"a","RefreshToken":"r","ExpiresAt":"2027-01-31T12:00:00Z"}""",
        };
        var other = new Dictionary<string, string> { [PhonePayloadExtensions.PayloadKey] = """{"Title":"Phone ride"}""" };

        // Act
        var isRead = userInfo.TryGetPayload(OAuthTokens.JsonTypeInfo, out var tokens);
        var isOtherRead = other.TryGetPayload(OAuthTokens.JsonTypeInfo, out _);

        // Assert
        isRead.ShouldBeTrue();
        tokens.ShouldBe(new OAuthTokens("a", "r", new DateTimeOffset(2027, 1, 31, 12, 0, 0, TimeSpan.Zero)));
        isOtherRead.ShouldBeFalse();
    }

    [Fact]
    public void Tokens_InALog_StaySecret()
    {
        // Act
        var text = new OAuthTokens("access-1", "refresh-1", _clock.Start, "id-1").ToString();

        // Assert
        foreach (var secret in new[] { "access-1", "refresh-1", "id-1" })
        {
            text.ShouldNotContain(secret);
        }
    }

    [Fact]
    public async Task AddOAuthSignIn_RegistersOneThatThePreviewCanUse()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TestWatchEvents.Unguarded);
        services.AddSingleton(new DialogService(new WatchiousTexts()));
        PreviewEssentials.AddTo(services, new PreviewWatch(PreviewPlatform.WearOS));

        // Act
        services.AddOAuthSignIn(options =>
        {
            options.ClientId = "watch";
            options.TokenEndpoint = new Uri("https://example.com/token");
        });
        var withoutClient = () => new ServiceCollection().AddOAuthSignIn(_ => { });

        // Assert
        await using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IOAuthSignIn>().ShouldNotBeNull();
        withoutClient.ShouldThrow<InvalidOperationException>().Message.ShouldContain("ClientId");
    }

    [Fact]
    public async Task SignInWithBrowser_ShowsTheServersPage_AndExchangesTheCode()
    {
        // Arrange
        var changes = CountChanges();
        _web.Answer = page => $"code=code-1&state={page["state"]}";
        _server.Answer(TokenAnswer);

        // Act
        var result = await _signIn.SignInWithBrowserAsync(TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(SignInResult.SignedIn);
        _web.LastPage!.AbsoluteUri.ShouldStartWith("https://example.com/authorize?tenant=1&");
        var page = QueryText.Read(_web.LastPage);
        var verifier = _server.Requests.ShouldHaveSingleItem().Split("code_verifier=")[1].Split('&')[0];
        verifier.Length.ShouldBe(43);
        page["code_challenge"].ShouldBe(Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))).Replace('+', '-').Replace('/', '_').TrimEnd('='));
        page["state"].Length.ShouldBe(43);
        page.Where(value => value.Key is not ("state" or "code_challenge")).Select(value => $"{value.Key}={value.Value}").Order(StringComparer.Ordinal).ShouldBe(
        [
            "audience=api", "client_id=watch", "code_challenge_method=S256", "redirect_uri=com.example.app:/signed-in", "response_type=code",
            "scope=openid offline_access", "tenant=1",
        ]);
        _server.Requests[0].ShouldBe(
            $"/token?client_id=watch&code=code-1&code_verifier={verifier}&grant_type=authorization_code&redirect_uri=com.example.app:/signed-in");
        var tokens = await _signIn.GetTokensAsync(TestContext.Current.CancellationToken);
        tokens.ShouldBe(new OAuthTokens("access-1", "refresh-1", _clock.Start.AddHours(1), "id-1"));
        changes.ShouldBe([_signIn]);
    }

    [Fact]
    public async Task SignInWithBrowser_EachTime_HasNewSecrets()
    {
        // Arrange
        _web.Answer = _ => "error=access_denied";

        // Act
        await _signIn.SignInWithBrowserAsync(TestContext.Current.CancellationToken);
        var first = QueryText.Read(_web.LastPage!);
        await _signIn.SignInWithBrowserAsync(TestContext.Current.CancellationToken);
        var second = QueryText.Read(_web.LastPage!);

        // Assert
        second["state"].ShouldNotBe(first["state"]);
        second["code_challenge"].ShouldNotBe(first["code_challenge"]);
    }

    [Theory]
    [InlineData("error=access_denied&state=other", "Denied")]
    [InlineData(null, "Cancelled")]
    public async Task SignInWithBrowser_UsersNo_IsAResult(string? answer, string expected)
    {
        // Arrange
        var changes = CountChanges();
        _web.Answer = _ => answer;

        // Act
        var result = await _signIn.SignInWithBrowserAsync(TestContext.Current.CancellationToken);

        // Assert
        result.ToString().ShouldBe(expected);
        _server.Requests.ShouldBeEmpty();
        changes.ShouldBeEmpty();
    }

    // Somebody else's answer must not sign the user in to that one's account.
    [Theory]
    [InlineData("code=code-1&state=other", "invalid_response")]
    [InlineData("code=code-1", "invalid_response")]
    [InlineData("error=invalid_scope&error_description=No+such+scope", "invalid_scope")]
    public async Task SignInWithBrowser_WrongAnswer_Throws(string answer, string expected)
    {
        // Arrange
        _web.Answer = _ => answer;

        // Act
        var exception = await Should.ThrowAsync<OAuthException>(_signIn.SignInWithBrowserAsync(TestContext.Current.CancellationToken));

        // Assert
        exception.Error.ShouldBe(expected);
        _server.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task SignInWithBrowser_ThatTheAppCancels_Throws()
    {
        // Arrange
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();

        // Act & Assert
        await Should.ThrowAsync<OperationCanceledException>(_signIn.SignInWithBrowserAsync(stop.Token));
    }

    [Fact]
    public async Task SignInWithBrowser_ServerRefusesTheCode_Throws()
    {
        // Arrange
        _web.Answer = page => $"code=code-1&state={page["state"]}";
        _server.Answer("""{"error":"invalid_grant"}""", HttpStatusCode.BadRequest);

        // Act
        var exception = await Should.ThrowAsync<OAuthException>(_signIn.SignInWithBrowserAsync(TestContext.Current.CancellationToken));

        // Assert
        exception.Error.ShouldBe("invalid_grant");
        _storage.Values.ShouldBeEmpty();
    }

    // As Google: another client for each way, and only that one can renew its tokens.
    [Fact]
    public async Task ClientOfTheBrowser_RenewsItsOwnTokens_WithoutTheSecret()
    {
        // Arrange
        using var signIn = Create(options =>
        {
            options.ClientSecret = "secret";
            options.BrowserClientId = "browser";
            options.AppleCallbackUrl = new Uri("com.google.browser:/oauth");
        });
        _web.Answer = page => $"code=code-1&state={page["state"]}";
        _server.Answer(TokenAnswer);
        _server.Answer(TokenAnswer);

        // Act
        await signIn.SignInWithBrowserAsync(TestContext.Current.CancellationToken);
        _clock.Advance(TimeSpan.FromHours(1));
        var tokens = await signIn.GetTokensAsync(TestContext.Current.CancellationToken);

        // Assert
        QueryText.Read(_web.LastPage!)["client_id"].ShouldBe("browser");
        _server.Requests[0].ShouldContain("client_id=browser&code=code-1&");
        _server.Requests[0].ShouldEndWith("&redirect_uri=com.google.browser:/oauth");
        _server.Requests[1].ShouldBe("/token?client_id=browser&grant_type=refresh_token&refresh_token=refresh-1");
        tokens!.ClientId.ShouldBe("browser");
    }

    [Fact]
    public async Task ClientOfThePhoneApp_RenewsItsTokens()
    {
        // Arrange
        var payload = new Dictionary<string, string>
        {
            [PhonePayloadExtensions.PayloadKey] = """{"AccessToken":"a","RefreshToken":"r","ExpiresAt":"2020-01-01T00:00:00Z","ClientId":"phone"}""",
        };
        payload.TryGetPayload(OAuthTokens.JsonTypeInfo, out var tokens).ShouldBeTrue();
        await _signIn.SignInAsync(tokens!);
        _server.Answer(TokenAnswer);

        // Act
        await _signIn.GetTokensAsync(TestContext.Current.CancellationToken);

        // Assert
        _server.Requests.ShouldHaveSingleItem().ShouldBe("/token?client_id=phone&grant_type=refresh_token&refresh_token=r");
    }

    private OAuthSignIn Create(Action<OAuthSignInOptions>? configure = null)
    {
        var options = new OAuthSignInOptions
        {
            ClientId = "watch",
            AuthorizationEndpoint = new Uri("https://example.com/authorize?tenant=1"),
            DeviceAuthorizationEndpoint = new Uri("https://example.com/device_authorization"),
            TokenEndpoint = new Uri("https://example.com/token"),
            Scope = "openid offline_access",
            Parameters = { ["audience"] = "api" },
        };
        configure?.Invoke(options);
        return new OAuthSignIn(options, new HttpClient(_server, disposeHandler: false), _storage, _web, TestWatchEvents.Unguarded, _clock);
    }

    private List<object?> CountChanges()
    {
        var changes = new List<object?>();
        _signIn.SignedInChanged += (sender, _) => changes.Add(sender);
        return changes;
    }

    private Task<SignInCode> RequestCodeAsync()
    {
        _server.Answer(CodeAnswer);
        return _signIn.RequestCodeAsync(TestContext.Current.CancellationToken);
    }

    // Returns the seconds at which the server was asked.
    private async Task<List<int>> PassTimeUntilAsync(Task waiting)
    {
        var seconds = new List<int>();
        for (var second = 1; second <= 600 && !waiting.IsCompleted; second++)
        {
            var requests = _server.Requests.Count;
            _clock.Advance(TimeSpan.FromSeconds(1));
            if (_server.Requests.Count > requests)
            {
                seconds.Add(second);
            }
        }

        await Task.WhenAny(waiting, Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        return seconds;
    }

    private sealed class FakeWebAuthenticator : IWebAuthenticator
    {
        // What the server sends back for the values of its page. Null: the user closes the page.
        public Func<Dictionary<string, string>, string?> Answer { get; set; } = _ => null;

        public Uri? LastPage { get; private set; }

        public Uri GetCallbackUrl(Uri? appleUrl = null) => appleUrl ?? new Uri("com.example.app:/signed-in");

        public Task<WebAuthenticatorResult> AuthenticateAsync(WebAuthenticatorOptions options, CancellationToken cancellationToken = default)
        {
            LastPage = options.Url;
            var answer = cancellationToken.IsCancellationRequested ? null : Answer(QueryText.Read(options.Url));
            return answer is null
                ? Task.FromException<WebAuthenticatorResult>(new TaskCanceledException())
                : Task.FromResult(new WebAuthenticatorResult(new Uri($"{options.CallbackUrl.OriginalString}?{answer}")));
        }
    }

    private sealed class FakeServer : HttpMessageHandler
    {
        private readonly Queue<Func<HttpResponseMessage>> _answers = [];

        public List<string> Requests { get; } = [];

        public string? LastAccept { get; private set; }

        public void Answer(string json, HttpStatusCode status = HttpStatusCode.OK)
        {
            _answers.Enqueue(() => new HttpResponseMessage(status) { Content = new StringContent(json) });
        }

        public void Fail(Exception exception)
        {
            _answers.Enqueue(() => throw exception);
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var form = Uri.UnescapeDataString((await request.Content!.ReadAsStringAsync(cancellationToken)).Replace('+', ' '));
            Requests.Add($"{request.RequestUri!.AbsolutePath}?{string.Join('&', form.Split('&').Order(StringComparer.Ordinal))}");
            LastAccept = request.Headers.Accept.ToString();
            return _answers.Dequeue()();
        }
    }

    private sealed class MemorySecureStorage : ISecureStorage
    {
        public Dictionary<string, string> Values { get; } = [];

        public Task<string?> GetAsync(string key) => Task.FromResult(Values.GetValueOrDefault(key));

        public Task SetAsync(string key, string value)
        {
            Values[key] = value;
            return Task.CompletedTask;
        }

        public bool Remove(string key) => Values.Remove(key);

        public void RemoveAll() => Values.Clear();
    }
}
