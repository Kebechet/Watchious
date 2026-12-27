using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Shouldly;
using SkiaSharp;
using Watchious.Images;
using Watchious.Preview;
using Watchious.Samples.Counter;
using Xunit;

namespace Watchious.Core.Tests;

// The live server as a live host uses it: patches in, events and confirmations out, over plain HTTP.
public class LiveTests
{
    private const string Token = "0123456789abcdef0123456789abcdef";

    [Fact]
    public async Task LiveHost_GetsTheAppsPatches_AndItsClicksReachTheApp()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = new HttpClient { BaseAddress = new Uri($"{server.Urls.First()}/{Token}/") };
        var start = await http.PostAsync("live/start?platform=watchos", content: null, cancellationToken);
        var host = new FakeLiveHost(http, await start.Content.ReadAsStringAsync(cancellationToken));
        await host.ReceiveUntilAsync(() => host.Mirror.Root.Descendants().Any(IsPlusOne), cancellationToken);

        // Act
        var click = await host.ClickAsync(host.Mirror.Root.Descendants().Single(IsPlusOne), cancellationToken);
        await host.ReceiveUntilAsync(() => host.Mirror.Root.Descendants().Any(node => node.Content == "Count: 1"), cancellationToken);

        // Assert
        start.StatusCode.ShouldBe(HttpStatusCode.OK);
        click.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        host.Mirror.Root.Descendants().ShouldContain(node => node.Content == "Count: 1");
    }

    [Fact]
    public async Task Route_TheLiveHostWasOpenedWith_OpensItsPage()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = new HttpClient { BaseAddress = new Uri($"{server.Urls.First()}/{Token}/") };
        var start = await http.PostAsync("live/start?platform=watchos", content: null, cancellationToken);
        var session = await start.Content.ReadAsStringAsync(cancellationToken);
        var host = new FakeLiveHost(http, session);

        // Act
        await http.PostAsJsonAsync($"live/events?session={session}", new { route = "/summary/7" }, cancellationToken);

        // Assert
        await host.ReceiveUntilAsync(() => host.Mirror.Root.Descendants().Any(node => node.Content == "You tapped 7 times."), cancellationToken);
    }

    [Fact]
    public async Task App_OnALiveHost_ComesInTheWatchsFirstLanguageThatItHas()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = new HttpClient { BaseAddress = new Uri($"{server.Urls.First()}/{Token}/") };

        // Act
        var start = await http.PostAsync("live/start?platform=watchos&languages=de-DE,sk-SK,en-GB", content: null, cancellationToken);
        var host = new FakeLiveHost(http, await start.Content.ReadAsStringAsync(cancellationToken));

        // Assert
        await host.ReceiveUntilAsync(() => host.Mirror.Root.Descendants().Any(node => node.Content == "Počet: 0"), cancellationToken);
    }

    [Fact]
    public async Task App_OnALiveHost_KnowsItsScreen()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = new HttpClient { BaseAddress = new Uri($"{server.Urls.First()}/{Token}/") };
        var start = await http.PostAsync("live/start?platform=wearos&width=432&height=432&density=2.125&isRound=true", content: null, cancellationToken);
        var session = await start.Content.ReadAsStringAsync(cancellationToken);
        var host = new FakeLiveHost(http, session);

        // Act
        await http.PostAsJsonAsync($"live/events?session={session}", new { route = "/device" }, cancellationToken);

        // Assert
        await host.ReceiveUntilAsync(
            () => host.Mirror.Root.Descendants().Any(node => node.Content == "Screen: 432 x 432 pixels, density 2.125"), cancellationToken);
    }

    [Fact]
    public async Task Page_ChangesTheWatchOfEachLiveHost_AlsoOfOneThatStartsLater()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = new HttpClient { BaseAddress = new Uri($"{server.Urls.First()}/{Token}/") };
        using var page = await OpenPageAsync(server, cancellationToken);
        var settings = await ReceiveAsync(page, cancellationToken);
        var watches = await ReceiveAsync(page, cancellationToken);
        var first = await StartHostAsync(http, "/power", cancellationToken);
        await first.ReceiveUntilAsync(() => Numbers(first).Contains("80"), cancellationToken);

        // Act
        await page.SendAsync("""{"settings":{"battery":"15"}}"""u8.ToArray(), WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
        await first.ReceiveUntilAsync(() => Numbers(first).Contains("15"), cancellationToken);
        var second = await StartHostAsync(http, "/power", cancellationToken);

        // Assert
        await second.ReceiveUntilAsync(() => Numbers(second).Contains("15"), cancellationToken);
        settings.GetProperty("settings").GetProperty("battery").GetString().ShouldBe("80");
        watches.GetProperty("watches").GetInt32().ShouldBe(0);
        (await ReceiveAsync(page, cancellationToken)).GetProperty("watches").GetInt32().ShouldBe(1);
        (await ReceiveAsync(page, cancellationToken)).GetProperty("watches").GetInt32().ShouldBe(2);

        // Without the percent sign, which has a space before it in some languages.
        static List<string> Numbers(FakeLiveHost host)
        {
            return host.Mirror.Root.Descendants().Where(node => node.Type == "LabeledContent")
                .Select(node => string.Concat(node.Attribute("Value")!.Where(char.IsAsciiDigit))).ToList();
        }
    }

    [Fact]
    public async Task Page_ShowsTheNotifications_AlsoWhenItOpensLater_AndTheLiveHostGetsNone()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = new HttpClient { BaseAddress = new Uri($"{server.Urls.First()}/{Token}/") };
        var host = await StartHostAsync(http, "/notifications", cancellationToken);
        await host.ReceiveUntilAsync(() => host.Mirror.Root.Descendants().Any(IsTip), cancellationToken);
        await host.ClickAsync(host.Mirror.Root.Descendants().Single(IsTip), cancellationToken);
        await host.ReceiveUntilAsync(() => host.Mirror.Root.Descendants().Any(node => node.Content == "Tip: done"), cancellationToken);

        // Act
        using var page = await OpenPageAsync(server, cancellationToken);
        await ReceiveAsync(page, cancellationToken);
        await ReceiveAsync(page, cancellationToken);
        var shown = await ReceiveAsync(page, cancellationToken);

        // Assert
        shown.GetProperty("notification").GetProperty("body").GetString().ShouldBe("Keep your back straight");

        static bool IsTip(UiNode node)
        {
            return node.Type == "Button" && node.Content == "Tip";
        }
    }

    [Fact]
    public async Task Page_WithoutTheToken_IsRefused()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = new HttpClient { BaseAddress = new Uri(server.Urls.First()) };

        // Act
        var refused = await http.GetAsync("/", cancellationToken);
        var page = await http.GetStringAsync($"/{Token}/", cancellationToken);

        // Assert
        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        page.ShouldContain("data-setting=\"battery\"");
    }

    [Fact]
    public async Task Messages_TheLiveHostDidntConfirm_AreSentAgain()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = new HttpClient { BaseAddress = new Uri($"{server.Urls.First()}/{Token}/") };
        var start = await http.PostAsync("live/start?platform=wearos", content: null, cancellationToken);
        var session = await start.Content.ReadAsStringAsync(cancellationToken);
        var lost = await http.GetByteArrayAsync($"live/messages?session={session}&ack=0", cancellationToken);

        // Act
        var again = await http.GetByteArrayAsync($"live/messages?session={session}&ack=0", cancellationToken);

        // Assert
        lost.ShouldNotBeEmpty();
        FakeLiveHost.ReadMessages(lost)[0].Sequence.ShouldBe(1);
        again.Take(lost.Length).ShouldBe(lost);
    }

    [Fact]
    public async Task Messages_TheLiveHostConfirmed_AreNotSentAgain()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = new HttpClient { BaseAddress = new Uri($"{server.Urls.First()}/{Token}/") };
        var start = await http.PostAsync("live/start?platform=wearos", content: null, cancellationToken);
        var session = await start.Content.ReadAsStringAsync(cancellationToken);
        var host = new FakeLiveHost(http, session);
        await host.ReceiveUntilAsync(() => host.Mirror.Root.Descendants().Any(IsPlusOne), cancellationToken);
        var received = host.LastSequence;
        await host.ClickAsync(host.Mirror.Root.Descendants().Single(IsPlusOne), cancellationToken);

        // Act
        var answer = await http.GetByteArrayAsync($"live/messages?session={session}&ack={received}", cancellationToken);

        // Assert
        var messages = FakeLiveHost.ReadMessages(answer);
        messages.ShouldNotBeEmpty();
        messages.ShouldAllBe(message => message.Sequence > received);
    }

    [Fact]
    public async Task Requests_OfAStoppedOrUnknownSession_AreNotFound()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = new HttpClient { BaseAddress = new Uri($"{server.Urls.First()}/{Token}/") };
        var start = await http.PostAsync("live/start?platform=wearos", content: null, cancellationToken);
        var session = await start.Content.ReadAsStringAsync(cancellationToken);

        // Act
        await http.PostAsync($"live/stop?session={session}", content: null, cancellationToken);
        var stopped = await http.GetAsync($"live/messages?session={session}", cancellationToken);
        var unknown = await http.GetAsync("live/messages?session=unknown", cancellationToken);
        var unknownEvent = await http.PostAsJsonAsync("live/events?session=unknown", new { applied = true }, cancellationToken);

        // Assert
        stopped.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        unknownEvent.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Image_ThatTheBuildDrew_IsThePictureWithTheWidthItIsShownAt()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var images = Directory.CreateTempSubdirectory("watchious").FullName;
        var photo = Path.Combine(images, "original.png");
        using (var bitmap = new SKBitmap(300, 200))
        {
            File.WriteAllBytes(photo, bitmap.Encode(SKEncodedImageFormat.Png, 100).ToArray());
        }

        AppImageRenderer.WritePreview(new AppImage(photo, new SKSize(45, 30)), images);
        await using var server = await StartServerAsync(cancellationToken, images);
        using var http = new HttpClient { BaseAddress = new Uri($"{server.Urls.First()}/{Token}/") };

        // Act
        var response = await http.GetAsync("images/original", cancellationToken);

        // Assert
        response.Content.Headers.ContentType!.MediaType.ShouldBe("image/png");
        response.Headers.GetValues("Watchious-Width").ShouldBe(["45"]);
        using var picture = SKBitmap.Decode(await response.Content.ReadAsByteArrayAsync(cancellationToken));
        picture.Info.Size.ShouldBe(new SKSizeI(90, 60));
    }

    [Fact]
    public async Task Image_ThatGoesIntoTheAppAsItIs_HasNoWidthOfItsOwn()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var images = Directory.CreateTempSubdirectory("watchious").FullName;
        byte[] photo = [1, 2, 3];
        await File.WriteAllBytesAsync(Path.Combine(images, "photo.jpg"), photo, cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(images, "notes.txt"), "No image", cancellationToken);
        await using var server = await StartServerAsync(cancellationToken, images);
        using var http = new HttpClient { BaseAddress = new Uri($"{server.Urls.First()}/{Token}/") };

        // Act
        var names = await http.GetFromJsonAsync<string[]>("images", cancellationToken);
        var response = await http.GetAsync("images/photo", cancellationToken);
        var missing = await http.GetAsync("images/other", cancellationToken);
        var outside = await http.GetAsync("images/..%2Fphoto", cancellationToken);

        // Assert
        names.ShouldBe(["photo"]);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("image/jpeg");
        response.Headers.Contains("Watchious-Width").ShouldBeFalse();
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        bytes.ShouldBe(photo);
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        outside.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Fonts_AreTheFilesOfTheApp()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var fonts = Directory.CreateTempSubdirectory("watchious").FullName;
        byte[] inter = [1, 2, 3];
        await File.WriteAllBytesAsync(Path.Combine(fonts, "Inter-Regular.ttf"), inter, cancellationToken);
        await using var server = await StartServerAsync(cancellationToken, fonts: fonts);
        using var http = new HttpClient { BaseAddress = new Uri($"{server.Urls.First()}/{Token}/") };

        // Act
        var names = await http.GetFromJsonAsync<string[]>("fonts", cancellationToken);
        var bytes = await http.GetByteArrayAsync("fonts/Inter-Regular.ttf", cancellationToken);
        var missing = await http.GetAsync("fonts/Other.ttf", cancellationToken);
        var outside = await http.GetAsync($"fonts/..%2F{Path.GetFileName(fonts)}%2FInter-Regular.ttf", cancellationToken);

        // Assert
        names.ShouldBe(["Inter-Regular.ttf"]);
        bytes.ShouldBe(inter);
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        outside.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Fonts_OfAnAppWithoutAny_AreNone()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var folder = Path.Combine(Directory.CreateTempSubdirectory("watchious").FullName, "Fonts");
        await using var server = await StartServerAsync(cancellationToken, fonts: folder);
        using var http = new HttpClient { BaseAddress = new Uri($"{server.Urls.First()}/{Token}/") };

        // Act
        var names = await http.GetFromJsonAsync<string[]>("fonts", cancellationToken);

        // Assert
        names.ShouldBeEmpty();
    }

    [Fact]
    public async Task Images_OfAnAppWithoutAny_AreNone()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken, Path.Combine(Path.GetTempPath(), "watchious-no-such-folder"));
        using var http = new HttpClient { BaseAddress = new Uri($"{server.Urls.First()}/{Token}/") };

        // Act
        var names = await http.GetFromJsonAsync<string[]>("images", cancellationToken);

        // Assert
        names.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("http://localhost:5293", "dotnet build -t:WatchiousLive -tl:off")]
    [InlineData("http://localhost:5300", "dotnet build -t:WatchiousLive -tl:off -p:WatchiousLivePort=5300")]
    [InlineData("http://0.0.0.0:5300", "dotnet build -t:WatchiousLive -tl:off -p:WatchiousLivePort=5300")]
    public void StartLiveHostCommand_PassesAnotherPortThanTheDefault_ToTheTarget(string listeningUrl, string expected)
    {
        // Act
        var command = WatchiousLive.StartLiveHostCommand(listeningUrl);

        // Assert
        command.ShouldBe(expected);
    }

    [Theory]
    [InlineData(".NETCoreApp,Version=v10.0", "net10.0")]
    [InlineData(".NETCoreApp,Version=v11.0", "net11.0")]
    public void NetFramework_NamesTheAppsDotnetVersion(string targetFrameworkName, string expected)
    {
        // Act
        var net = WatchiousLive.NetFramework(targetFrameworkName);

        // Assert
        net.ShouldBe(expected);
    }

    private static async Task<Microsoft.AspNetCore.Builder.WebApplication> StartServerAsync(CancellationToken cancellationToken, string? images = null, string? fonts = null)
    {
        var options = new WatchiousLiveOptions { Url = "http://127.0.0.1:0", AccessToken = Token };
        options.ImagesDirectory = images ?? options.ImagesDirectory;
        options.FontsDirectory = fonts ?? options.FontsDirectory;
        var server = WatchiousLive.Start(CounterApp.CreateWatchiousApp, options);
        await server.StartAsync(cancellationToken);
        return server;
    }

    private static async Task<FakeLiveHost> StartHostAsync(HttpClient http, string route, CancellationToken cancellationToken)
    {
        var start = await http.PostAsync("live/start?platform=wearos", content: null, cancellationToken);
        var session = await start.Content.ReadAsStringAsync(cancellationToken);
        await http.PostAsJsonAsync($"live/events?session={session}", new { route }, cancellationToken);
        return new FakeLiveHost(http, session);
    }

    private static async Task<ClientWebSocket> OpenPageAsync(Microsoft.AspNetCore.Builder.WebApplication server, CancellationToken cancellationToken)
    {
        var page = new ClientWebSocket();
        await page.ConnectAsync(new Uri($"{server.Urls.First().Replace("http://", "ws://", StringComparison.Ordinal)}/{Token}/live/page"), cancellationToken);
        return page;
    }

    // Without the app's complications and cards, which come whenever it has asked for their entries.
    private static async Task<JsonElement> ReceiveAsync(ClientWebSocket page, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (true)
        {
            var buffer = new byte[8192];
            var result = await page.ReceiveAsync(buffer, timeout.Token);
            result.EndOfMessage.ShouldBeTrue();
            var message = JsonDocument.Parse(buffer.AsMemory(0, result.Count)).RootElement;
            if (!message.TryGetProperty("complication", out _) && !message.TryGetProperty("card", out _))
            {
                return message;
            }
        }
    }

    private static bool IsPlusOne(UiNode node)
    {
        return node.Type == "Button" && node.Content == "+1";
    }
}
