using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Navigation;
using Watchious.Preview;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

public class WebAuthenticatorTests
{
    private const string Pkce = "client_id=watch&response_type=code&code_challenge=abc&code_challenge_method=S256";

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    [Fact]
    public void Result_ReadsTheAnswer()
    {
        // Act
        var result = new WebAuthenticatorResult(new Uri(
            "com.example.app:/signed-in?code=a%2Fb&note=two+words&empty=&flag#access_token=t1&refresh_token=t2&id_token=t3&expires_in=60&refresh_token_expires_in=120&next=x=y"))
        {
            Timestamp = DateTimeOffset.UnixEpoch,
        };

        // Assert
        result.Get("code").ShouldBe("a/b");
        result.Get("note").ShouldBe("two words");
        result.Get("empty").ShouldBe("");
        result.Get("flag").ShouldBe("");
        result.Get("next").ShouldBe("x=y");
        result.Get("other").ShouldBeNull();
        (result.AccessToken, result.RefreshToken, result.IdToken).ShouldBe(("t1", "t2", "t3"));
        result.ExpiresIn.ShouldBe(DateTimeOffset.UnixEpoch.AddMinutes(1));
        result.RefreshTokenExpiresIn.ShouldBe(DateTimeOffset.UnixEpoch.AddMinutes(2));
    }

    [Fact]
    public void Result_InALog_StaysSecret()
    {
        // Act
        var text = new WebAuthenticatorResult(new Uri("com.example.app:/signed-in?code=secret&state=s")).ToString();

        // Assert
        text.ShouldBe("WebAuthenticatorResult { code, state }");
    }

    [Fact]
    public async Task Test_GetsAMadeUpCode()
    {
        // Arrange
        await using var watch = await StartAsync();
        var web = watch.Services.GetRequiredService<IWebAuthenticator>();
        var signingIn = web.AuthenticateAsync(CreatePage(web, "&state=s%201%26code%3Dc"), web.GetCallbackUrl(), TestContext.Current.CancellationToken);

        // Act
        await watch.WaitForAsync("login.example.com", cancellationToken: TestContext.Current.CancellationToken);
        await watch.Find<Button>("Sign in").TapAsync();

        // Assert
        var result = await signingIn.WaitAsync(Limit, TestContext.Current.CancellationToken);
        result.CallbackUri.AbsoluteUri.ShouldBe("http://localhost:5291/signed-in?code=made-up-code&state=s%201%26code%3Dc");
    }

    [Fact]
    public async Task Test_ClosesThePage()
    {
        // Arrange
        await using var watch = await StartAsync();
        var web = watch.Services.GetRequiredService<IWebAuthenticator>();
        var signingIn = web.AuthenticateAsync(CreatePage(web), web.GetCallbackUrl(), TestContext.Current.CancellationToken);

        // Act
        await watch.WaitForAsync("login.example.com", cancellationToken: TestContext.Current.CancellationToken);
        await watch.Find<Button>("Cancel").TapAsync();

        // Assert
        await Should.ThrowAsync<TaskCanceledException>(signingIn.WaitAsync(Limit, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task App_ThatCancels_ClosesTheQuestion()
    {
        // Arrange
        await using var watch = await StartAsync();
        var dialogs = watch.Services.GetRequiredService<DialogService>();
        var web = watch.Services.GetRequiredService<IWebAuthenticator>();
        using var stop = new CancellationTokenSource();
        var signingIn = web.AuthenticateAsync(CreatePage(web), web.GetCallbackUrl(), stop.Token);
        var wasOpen = dialogs.Current is not null;

        // Act
        await stop.CancelAsync();

        // Assert
        await Should.ThrowAsync<OperationCanceledException>(signingIn.WaitAsync(Limit, TestContext.Current.CancellationToken));
        wasOpen.ShouldBeTrue();
        dialogs.Current.ShouldBeNull();
    }

    [Fact]
    public async Task Browser_BringsTheAnswerBack()
    {
        // Arrange
        var pages = new List<Uri>();
        using var log = new RecordingLoggerProvider();
        var web = CreateWithBrowser(pages.Add, log);
        using var browser = new HttpClient();
        var page = CreatePage(web, "&scope=openid%20profile");

        // Act
        var signingIn = web.AuthenticateAsync(page, web.GetCallbackUrl(), TestContext.Current.CancellationToken);
        await WaitForPagesAsync(pages, 1);
        using var other = await browser.GetAsync(new Uri(web.GetCallbackUrl(), "/favicon.ico"), TestContext.Current.CancellationToken);
        // Another site's name that points at this computer.
        using var strange = new HttpRequestMessage(HttpMethod.Get, $"{web.GetCallbackUrl()}?code=strange") { Headers = { Host = "example.com" } };
        using var refusal = await browser.SendAsync(strange, TestContext.Current.CancellationToken);
        var wasWaiting = !signingIn.IsCompleted;
        var text = await browser.GetStringAsync($"{web.GetCallbackUrl()}?code=c%2B1&state=s", TestContext.Current.CancellationToken);
        var result = await signingIn.WaitAsync(Limit, TestContext.Current.CancellationToken);

        // Assert
        pages.ShouldBe([page]);
        log.Entries.ShouldContain(entry => entry.Message == $"The sign-in page is {page.AbsoluteUri}");
        other.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        refusal.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        wasWaiting.ShouldBeTrue();
        text.ShouldContain("You can close this tab.");
        (result.Get("code"), result.Get("state")).ShouldBe(("c+1", "s"));
        // The address is free again.
        await Should.ThrowAsync<HttpRequestException>(browser.GetAsync(web.GetCallbackUrl(), TestContext.Current.CancellationToken));
    }

    // Whoever closed the browser's tab taps "Sign in" again.
    [Fact]
    public async Task Browser_SecondTry_EndsTheFirst()
    {
        // Arrange
        var pages = new List<Uri>();
        var web = CreateWithBrowser(pages.Add);
        using var browser = new HttpClient();
        var first = web.AuthenticateAsync(CreatePage(web), web.GetCallbackUrl(), TestContext.Current.CancellationToken);
        await WaitForPagesAsync(pages, 1);

        // Act
        var second = web.AuthenticateAsync(CreatePage(web), web.GetCallbackUrl(), TestContext.Current.CancellationToken);
        await WaitForPagesAsync(pages, 2);
        await browser.GetStringAsync($"{web.GetCallbackUrl()}?code=c2", TestContext.Current.CancellationToken);

        // Assert
        await Should.ThrowAsync<OperationCanceledException>(first.WaitAsync(Limit, TestContext.Current.CancellationToken));
        (await second.WaitAsync(Limit, TestContext.Current.CancellationToken)).Get("code").ShouldBe("c2");
    }

    [Theory]
    [InlineData("response_type=code&code_challenge=abc&code_challenge_method=S256", "a client_id")]
    [InlineData("client_id=watch&response_type=token&code_challenge=abc&code_challenge_method=S256", "response_type=code")]
    [InlineData("client_id=watch&response_type=code&code_challenge_method=S256", "a code_challenge")]
    [InlineData("client_id=watch&response_type=code&code_challenge=abc&code_challenge_method=plain", "code_challenge_method=S256")]
    public async Task WearOS_PageWithoutPkce_SaysWhatIsMissing(string query, string expected)
    {
        // Arrange
        await using var watch = await StartAsync();
        await using var appleWatch = await StartAsync(WatchPlatform.watchOS);
        var web = watch.Services.GetRequiredService<IWebAuthenticator>();
        var appleWeb = appleWatch.Services.GetRequiredService<IWebAuthenticator>();
        var page = CreatePage(web, "", query);

        // Act
        var exception = await Should.ThrowAsync<ArgumentException>(
            () => web.AuthenticateAsync(page, web.GetCallbackUrl(), TestContext.Current.CancellationToken).WaitAsync(Limit, TestContext.Current.CancellationToken));
        _ = appleWeb.AuthenticateAsync(page, web.GetCallbackUrl(), TestContext.Current.CancellationToken);

        // Assert
        exception.Message.ShouldContain($"It needs {expected} in its address");
        appleWatch.Services.GetRequiredService<DialogService>().Current.ShouldNotBeNull();
    }

    [Fact]
    public async Task WearOS_PageThatReturnsElsewhere_Throws()
    {
        // Arrange
        await using var watch = await StartAsync();
        var web = watch.Services.GetRequiredService<IWebAuthenticator>();
        var page = new Uri($"https://login.example.com/authorize?{Pkce}&redirect_uri=com.example.app%3A%2Fsigned-in");

        // Act
        var exception = await Should.ThrowAsync<ArgumentException>(
            () => web.AuthenticateAsync(page, web.GetCallbackUrl(), TestContext.Current.CancellationToken).WaitAsync(Limit, TestContext.Current.CancellationToken));

        // Assert
        exception.Message.ShouldContain("It needs redirect_uri=http://localhost:5291/signed-in in its address");
    }

    [Theory]
    [InlineData("com.example.app:/authorize")]
    [InlineData("file:///authorize")]
    public async Task PageThatIsNoWebPage_Throws(string page)
    {
        // Arrange
        await using var watch = await StartAsync(WatchPlatform.watchOS);
        var web = watch.Services.GetRequiredService<IWebAuthenticator>();

        // Act
        var signingIn = () => web.AuthenticateAsync(new Uri(page), web.GetCallbackUrl(), TestContext.Current.CancellationToken)
            .WaitAsync(Limit, TestContext.Current.CancellationToken);

        // Assert
        await signingIn.ShouldThrowAsync<ArgumentException>();
        watch.Services.GetRequiredService<DialogService>().Current.ShouldBeNull();
    }

    [Fact]
    public async Task OtherCallback_Throws()
    {
        // Arrange
        await using var watch = await StartAsync(WatchPlatform.watchOS);
        var web = watch.Services.GetRequiredService<IWebAuthenticator>();
        var other = new Uri("com.example.app:/signed-in");

        // Act
        var exception = await Should.ThrowAsync<ArgumentException>(
            () => web.AuthenticateAsync(CreatePage(web), other, TestContext.Current.CancellationToken).WaitAsync(Limit, TestContext.Current.CancellationToken));

        // Assert
        exception.Message.ShouldContain("only from http://localhost:5291/signed-in here, not from com.example.app:/signed-in");
        web.GetCallbackUrl(other).ShouldBe(new Uri("http://localhost:5291/signed-in"));
    }

    private static Uri CreatePage(IWebAuthenticator web, string more = "", string query = Pkce)
    {
        return new Uri($"https://login.example.com/authorize?{query}&redirect_uri={Uri.EscapeDataString(web.GetCallbackUrl().OriginalString)}{more}");
    }

    private static Task<TestWatch> StartAsync(WatchPlatform platform = WatchPlatform.WearOS)
    {
        return TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Platform = platform });
    }

    private static PreviewWebAuthenticator CreateWithBrowser(Action<Uri> openInBrowser, RecordingLoggerProvider? log = null)
    {
        using var free = new TcpListener(IPAddress.Loopback, 0);
        free.Start();
        var port = ((IPEndPoint)free.LocalEndpoint).Port;
        var watch = new PreviewWatch(PreviewPlatform.WearOS) { OpenInBrowser = openInBrowser };
        var logger = (log ?? new RecordingLoggerProvider()).CreateLogger("Preview");
        return new PreviewWebAuthenticator(watch, new DialogService(new WatchiousTexts()), logger, $"http://localhost:{port}");
    }

    private static async Task WaitForPagesAsync(List<Uri> pages, int count)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(Limit);
        while (pages.Count < count)
        {
            await Task.Delay(20, limit.Token);
        }
    }
}
