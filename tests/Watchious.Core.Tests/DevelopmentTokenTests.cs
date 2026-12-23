using System.Net;
using Shouldly;
using Watchious.Preview;
using Watchious.Samples.Counter;
using Xunit;

namespace Watchious.Core.Tests;

public class DevelopmentTokenTests
{
    private const string Token = "0123456789abcdef0123456789abcdef";

    [Theory]
    [InlineData("/live/start")]
    [InlineData("/live/messages?session=x")]
    [InlineData("/0123456789abcdef0123456789abcdeX/live/start")]
    [InlineData("/0123456789abcdef0123456789abcdef0/live/start")]
    [InlineData("//live/start")]
    [InlineData("/")]
    public async Task Live_WithoutTheToken_IsRefused(string path)
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = WatchiousLive.Start(CounterApp.CreateWatchiousApp, new WatchiousLiveOptions { Url = "http://127.0.0.1:0", AccessToken = Token });
        await server.StartAsync(cancellationToken);
        using var http = new HttpClient();

        // Act
        using var response = await http.PostAsync(server.Urls.First() + path, content: null, cancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("/", HttpStatusCode.Forbidden)]
    [InlineData("/inspector.js", HttpStatusCode.Forbidden)]
    [InlineData("/inspector/app/events", HttpStatusCode.Forbidden)]
    [InlineData($"/{Token}/", HttpStatusCode.OK)]
    [InlineData($"/{Token}?platform=watchos", HttpStatusCode.OK)]
    [InlineData($"/{Token}/inspector.js", HttpStatusCode.OK)]
    public async Task Inspector_ServesItsPage_OnlyWithTheToken(string path, HttpStatusCode expected)
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = WatchiousInspector.Start(new WatchiousInspectorOptions { Url = "http://127.0.0.1:0", OpenBrowser = false, AccessToken = Token });
        await server.StartAsync(cancellationToken);
        using var http = new HttpClient();

        // Act
        using var response = await http.GetAsync(server.Urls.First() + path, cancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expected);
    }

    [Fact]
    public async Task InspectorPage_WithoutTheLastSlash_IsRedirectedToItsFolder()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = WatchiousInspector.Start(new WatchiousInspectorOptions { Url = "http://127.0.0.1:0", OpenBrowser = false, AccessToken = Token });
        await server.StartAsync(cancellationToken);
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });

        // Act
        using var response = await http.GetAsync($"{server.Urls.First()}/{Token}?platform=watchos", cancellationToken);

        // Assert
        response.Headers.Location?.OriginalString.ShouldBe($"/{Token}/?platform=watchos");
    }

    [Fact]
    public void ReadOrCreate_ReadAgain_GivesTheSameToken()
    {
        // Arrange
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "development-token");

        // Act
        var first = DevelopmentToken.ReadOrCreate(path);
        var second = DevelopmentToken.ReadOrCreate(path);

        // Assert
        first.Length.ShouldBe(32);
        second.ShouldBe(first);
        if (!OperatingSystem.IsWindows())
        {
            File.GetUnixFileMode(path).ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("0123456789abcdef/0123456789abcdef")]
    public void ReadOrCreate_WithAnUnusableFile_WritesANewToken(string saved)
    {
        // Arrange
        var path = Path.Combine(Directory.CreateTempSubdirectory().FullName, "development-token");
        File.WriteAllText(path, saved);

        // Act
        var token = DevelopmentToken.ReadOrCreate(path);

        // Assert
        token.Length.ShouldBe(32);
        File.ReadAllText(path).ShouldBe(token);
    }

    [Fact]
    public void ReadOrCreate_WhereNothingCanBeSaved_StillGivesAToken()
    {
        // Arrange: a file where the folder would be.
        var file = Path.GetTempFileName();

        // Act
        var token = DevelopmentToken.ReadOrCreate(Path.Combine(file, "development-token"));

        // Assert
        token.Length.ShouldBe(32);
    }
}
