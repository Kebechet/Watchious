using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Preview;
using Watchious.Samples.Counter;
using Xunit;

namespace Watchious.Core.Tests;

public class PreviewTests
{
    [Fact]
    public async Task Session_SendsPatchesAndDispatchesThePageEvents()
    {
        // Arrange
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false };
        await using var server = WatchiousPreview.Start(SampleApp.CreateOnNewWatch, options);
        await server.StartAsync(TestContext.Current.CancellationToken);
        using var socket = await ConnectAsync(server, "platform=watchos");
        var tree = new HostTree();
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));

        // Act
        await ClickAsync(socket, tree, "+1");
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));
        await ClickAsync(socket, tree, "Device");
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));

        // Assert
        var contents = tree.Root.Descendants().Select(node => node.Content).ToList();
        contents.ShouldContain("Count: 1");
        contents.ShouldContain("watchOS");
        contents.ShouldContain("Watchious Preview, virtual");
        contents.OfType<string>().ShouldContain(content => content.StartsWith("Battery: 80", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Session_WithARoute_OpensItsPageOnTheRootPage()
    {
        // Arrange
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false };
        await using var server = WatchiousPreview.Start(SampleApp.CreateOnNewWatch, options);
        await server.StartAsync(TestContext.Current.CancellationToken);
        var tree = new HostTree();

        // Act
        using var socket = await ConnectAsync(server, "platform=watchos&route=%2Fsummary%2F7");
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));

        // Assert
        tree.Root.Descendants().Where(node => node.Type == "Page").Select(page => page.Attribute("Route")).ShouldBe(["/", "/summary/7"]);
    }

    [Fact]
    public async Task Session_OnAnotherWatch_ShowsTheOpenPagesAgain()
    {
        // Arrange
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false };
        await using var server = WatchiousPreview.Start(SampleApp.CreateOnNewWatch, options);
        await server.StartAsync(TestContext.Current.CancellationToken);
        using var socket = await ConnectAsync(server, "platform=wearos&width=454&height=454&density=2&isRound=true&route=%2Fscreen");
        var large = new HostTree();
        large.Apply(Patch.ReadAll(await ReceiveAsync(socket)));
        large.Apply(Patch.ReadAll(await ReceiveAsync(socket)));

        // Act
        await SendAsync(socket, new { screen = new { width = 384, height = 384, density = 2, isRound = true } });
        var status = Encoding.UTF8.GetString(await ReceiveAsync(socket, WebSocketMessageType.Text));
        var small = new HostTree();
        small.Apply(Patch.ReadAll(await ReceiveAsync(socket)));

        // Assert
        large.Root.Descendants().Select(node => node.Content).ShouldContain("Large screen");
        status.ShouldBe("""{"status":"reset"}""");
        small.Root.Descendants().Select(node => node.Content).ShouldContain("Small screen");
        small.Root.Descendants().Where(node => node.Type == "Page").Select(page => page.Attribute("Route")).ShouldBe(["/", "/screen"]);
    }

    [Fact]
    public async Task Session_WhenThePageDimsTheScreen_TellsTheApp()
    {
        // Arrange
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false };
        await using var server = WatchiousPreview.Start(
            () => WatchiousApp.CreateBuilder().UseWatchiousApp<AmbientPage>().Build(),
            options);
        await server.StartAsync(TestContext.Current.CancellationToken);
        using var socket = await ConnectAsync(server, "platform=wearos&ambient=true");
        var tree = new HostTree();
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));
        var dimmed = tree.Root.Descendants().Single(node => node.Type == "Label").Content;

        // Act
        await SendAsync(socket, new { settings = new { ambient = "false" } });
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));

        // Assert
        dimmed.ShouldBe("Dimmed");
        tree.Root.Descendants().Single(node => node.Type == "Label").Content.ShouldBe("Lit");
    }

    [Fact]
    public async Task Session_WhenThePageSwitchesAnAccessibilitySetting_TellsTheApp()
    {
        // Arrange
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false };
        await using var server = WatchiousPreview.Start(
            () => WatchiousApp.CreateBuilder().UseWatchiousApp<AnimationsPage>().Build(),
            options);
        await server.StartAsync(TestContext.Current.CancellationToken);
        using var socket = await ConnectAsync(server, "platform=watchos&accessibility=ReduceMotion,HighContrast");
        var tree = new HostTree();
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));
        var before = Texts(tree);

        // Act
        await SendAsync(socket, new { settings = new { accessibility = "HighContrast" } });
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));

        // Assert
        before.ShouldContain("Reduce Motion is on");
        Texts(tree).ShouldContain("Reduce Motion is off");

        static List<string> Texts(HostTree tree)
        {
            return tree.Root.Descendants().Where(node => node.Type == "Label").Select(node => node.Content!).ToList();
        }
    }

    [Theory]
    [InlineData("sk", "sk-SK", "Počet: 0")]
    [InlineData("en", "en-US", "Count: 0")]
    public async Task Session_WithALanguage_ShowsTheAppInIt_AndNamesTheOthers(string language, string culture, string text)
    {
        // Arrange
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false };
        await using var server = WatchiousPreview.Start(SampleApp.CreateOnNewWatch, options);
        await server.StartAsync(TestContext.Current.CancellationToken);
        using var socket = await OpenAsync(server, $"platform=wearos&languages={language}");
        var tree = new HostTree();

        // Act
        var languages = Encoding.UTF8.GetString(await ReceiveAsync(socket, WebSocketMessageType.Text));
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));

        // Assert
        languages.ShouldBe($$"""{"languages":["en","ar","sk"],"language":"{{culture}}"}""");
        tree.Root.Descendants().Select(node => node.Content).ShouldContain(text);
    }

    // As the watches do: Wear OS lays out every app in the user's direction, an Apple Watch only one that has their language.
    [Theory]
    [InlineData("wearos", "ar", true)]
    [InlineData("watchos", "ar", true)]
    [InlineData("wearos", "he", true)]
    [InlineData("watchos", "he", false)]
    [InlineData("wearos", "sk", false)]
    public async Task Session_InARightToLeftLanguage_TurnsTheScreenAround(string platform, string language, bool isRightToLeft)
    {
        // Arrange
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false };
        await using var server = WatchiousPreview.Start(SampleApp.CreateOnNewWatch, options);
        await server.StartAsync(TestContext.Current.CancellationToken);
        using var socket = await OpenAsync(server, $"platform={platform}&languages={language}");
        await ReceiveAsync(socket, WebSocketMessageType.Text);

        // Act
        var next = isRightToLeft ? Encoding.UTF8.GetString(await ReceiveAsync(socket, WebSocketMessageType.Text)) : null;
        var patches = Patch.ReadAll(await ReceiveAsync(socket));

        // Assert
        next.ShouldBe(isRightToLeft ? """{"isRightToLeft":true}""" : null);
        patches.ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData("Inter.ttf", "font/ttf")]
    [InlineData("Icons.OTF", "font/otf")]
    public async Task Font_IsTheFileOfTheApp(string name, string mediaType)
    {
        // Arrange
        var fonts = Directory.CreateTempSubdirectory("watchious").FullName;
        await File.WriteAllBytesAsync(Path.Combine(fonts, name), [1, 2, 3], TestContext.Current.CancellationToken);
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false, FontsDirectory = fonts };
        await using var server = WatchiousPreview.Start(SampleApp.CreateOnNewWatch, options);
        await server.StartAsync(TestContext.Current.CancellationToken);
        using var client = new HttpClient { BaseAddress = new Uri(server.Urls.First()) };

        // Act
        var font = await client.GetAsync($"/fonts/{name}", TestContext.Current.CancellationToken);

        // Assert
        font.EnsureSuccessStatusCode();
        font.Content.Headers.ContentType!.MediaType.ShouldBe(mediaType);
    }

    [Fact]
    public async Task Page_ServesTheRendererAndItsStyles()
    {
        // Arrange
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false };
        await using var server = WatchiousPreview.Start(SampleApp.CreateOnNewWatch, options);
        await server.StartAsync(TestContext.Current.CancellationToken);
        using var client = new HttpClient { BaseAddress = new Uri(server.Urls.First()) };

        // Act
        var page = await client.GetStringAsync("/", TestContext.Current.CancellationToken);
        var script = await client.GetStringAsync("/preview.js", TestContext.Current.CancellationToken);
        var missingImage = await client.GetAsync("/images/..%2Fsecret", TestContext.Current.CancellationToken);

        // Assert
        page.ShouldContain("preview.js");
        script.ShouldContain("applyPatches");
        missingImage.IsSuccessStatusCode.ShouldBeFalse();
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/watches")]
    public async Task Page_LoadsEverythingFromThePreviewItself(string path)
    {
        // Arrange
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false };
        await using var server = WatchiousPreview.Start(SampleApp.CreateOnNewWatch, options);
        await server.StartAsync(TestContext.Current.CancellationToken);

        // Act and Assert
        await LoadEverythingAsync(server, path);
    }

    [Fact]
    public async Task InspectorPage_LoadsEverythingFromTheInspectorItself()
    {
        // Arrange
        var options = new WatchiousInspectorOptions { Url = "http://127.0.0.1:0", OpenBrowser = false, AccessToken = "token" };
        await using var server = WatchiousInspector.Start(options);
        await server.StartAsync(TestContext.Current.CancellationToken);

        // Act and Assert
        await LoadEverythingAsync(server, "/token/");
    }

    [Theory]
    [InlineData("complication", "taps")]
    [InlineData("card", "today")]
    public async Task Session_SendsWhatTheWatchShowsOutsideOfTheApp(string kind, string id)
    {
        // Arrange
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false };
        await using var server = WatchiousPreview.Start(SampleApp.CreateOnNewWatch, options);
        await server.StartAsync(TestContext.Current.CancellationToken);
        using var socket = await ConnectAsync(server, "platform=watchos");

        // Act
        JsonElement shown;
        do
        {
            var (type, message) = await ReceiveNextAsync(socket);
            var json = type == WebSocketMessageType.Text ? JsonDocument.Parse(message).RootElement : default;
            shown = json.ValueKind == JsonValueKind.Object && json.TryGetProperty(kind, out var found) ? found : default;
        }
        while (shown.ValueKind == JsonValueKind.Undefined || shown.GetProperty("id").GetString() != id);

        // Assert
        shown.GetProperty("platform").GetString().ShouldBe("watchos");
        var entry = JsonDocument.Parse(shown.GetProperty("data").GetString()!).RootElement.GetProperty("entries")[0];
        entry.GetProperty("title").GetProperty("text").GetString().ShouldBe("Taps");
    }

    // The page's script and styles, and the icon font that these name: they have to be there without a connection, too.
    private static async Task LoadEverythingAsync(WebApplication server, string path)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = new HttpClient { BaseAddress = new Uri(server.Urls.First()) };
        var page = new Uri(client.BaseAddress, path);
        var html = await client.GetStringAsync(page, cancellationToken);
        var names = Regex.Matches(html, "<(?:script src|link [^>]*href)=\"([^\"]+)\"").Select(match => match.Groups[1].Value).ToList();
        names.ShouldContain("preview.css");
        var styles = await client.GetStringAsync(new Uri(page, "preview.css"), cancellationToken);
        names.AddRange(Regex.Matches(styles, """url\("([^"]+)"\)""").Select(match => match.Groups[1].Value));
        names.ShouldContain("material-icons-round.woff2");

        foreach (var name in names)
        {
            var response = await client.GetAsync(new Uri(page, name), cancellationToken);

            new Uri(page, name).Authority.ShouldBe(client.BaseAddress.Authority);
            response.IsSuccessStatusCode.ShouldBeTrue(name);
            response.Content.Headers.ContentType?.ToString().ShouldBe(Path.GetExtension(name) switch
            {
                ".js" => "text/javascript; charset=utf-8",
                ".css" => "text/css; charset=utf-8",
                _ => "font/woff2",
            });
        }
    }

    [Fact]
    public async Task Session_ReadsAClickWhileAnEarlierHandlerStillRuns()
    {
        // Arrange
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false };
        await using var server = WatchiousPreview.Start(
            () => WatchiousApp.CreateBuilder().UseWatchiousApp<StartStopPage>().Build(),
            options);
        await server.StartAsync(TestContext.Current.CancellationToken);
        using var socket = await ConnectAsync(server, "platform=wearos");
        var tree = new HostTree();
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));
        await ClickAsync(socket, tree, "Start");
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));

        // Act
        await ClickAsync(socket, tree, "Stop");
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));

        // Assert
        tree.Root.Descendants().Select(node => node.Content).ShouldContain("Stopped");
    }

    [Fact]
    public void Images_AreServedOnlyFromTheirFolder()
    {
        // Arrange
        var folder = Directory.CreateTempSubdirectory("watchious-preview-");
        try
        {
            var images = folder.CreateSubdirectory("Images");
            File.WriteAllBytes(Path.Combine(images.FullName, "logo.png"), [1]);
            File.WriteAllBytes(Path.Combine(folder.FullName, "secret.png"), [2]);

            // Act
            var image = PreviewImages.Find(images.FullName, "logo");
            var outsideImage = PreviewImages.Find(images.FullName, "../secret");

            // Assert
            image.ShouldBeOfType<PhysicalFileHttpResult>();
            outsideImage.ShouldBeOfType<NotFound>();
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Session_AnswersPermissionQuestions_AsPickedOnThePage()
    {
        // Arrange
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false };
        await using var server = WatchiousPreview.Start(
            () => WatchiousApp.CreateBuilder().UseWatchiousApp<MicrophonePage>().Build(),
            options);
        await server.StartAsync(TestContext.Current.CancellationToken);
        using var socket = await ConnectAsync(server, "platform=watchos&permissions=Restricted");
        var tree = new HostTree();
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));
        var before = tree.Root.Descendants().Single(node => node.Type == "Label").Content;

        // Act
        await SendAsync(socket, new { settings = new { permissions = "Limited" } });
        await ClickAsync(socket, tree, "Ask");
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));

        // Assert
        before.ShouldBe("Restricted");
        tree.Root.Descendants().Single(node => node.Type == "Label").Content.ShouldBe("Limited");
    }

    [Fact]
    public async Task Session_WhenThePageDrainsTheBattery_ShowsItInTheApp()
    {
        // Arrange
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false };
        await using var server = WatchiousPreview.Start(
            () => WatchiousApp.CreateBuilder().UseWatchiousApp<PowerPage>().Build(),
            options);
        await server.StartAsync(TestContext.Current.CancellationToken);
        using var socket = await ConnectAsync(server, "platform=wearos&battery=20");
        var tree = new HostTree();
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));
        var before = Numbers(tree);

        // Act
        await SendAsync(socket, new { settings = new { battery = "5" } });
        while (!Numbers(tree).Contains("5"))
        {
            tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));
        }

        // Assert
        before.ShouldContain("20");

        // Without the percent sign, which has a space before it in some languages.
        static List<string> Numbers(HostTree tree)
        {
            return tree.Root.Descendants().Where(node => node.Type == "LabeledContent")
                .Select(node => string.Concat(node.Attribute("Value")!.Where(char.IsAsciiDigit))).ToList();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Session_WhenThePageTapsAToggleOfTheControlCenter_TellsTheApp(bool isOn)
    {
        // Arrange
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false };
        await using var server = WatchiousPreview.Start(SampleApp.CreateOnNewWatch, options);
        await server.StartAsync(TestContext.Current.CancellationToken);
        using var socket = await ConnectAsync(server, "platform=watchos");
        await ReceiveToggleAsync(isOn: true);
        await TapToggleAsync(!isOn);
        await ReceiveToggleAsync(!isOn);

        // Act
        await TapToggleAsync(isOn);

        // Assert
        await ReceiveToggleAsync(isOn);

        Task TapToggleAsync(bool isOn)
        {
            return SendAsync(socket, new { toggle = new { id = SoundToggle.Id, isOn } });
        }

        // Ends with a TaskCanceledException when it doesn't come.
        async Task ReceiveToggleAsync(bool isOn)
        {
            var expected = $"\\u0022isOn\\u0022:{(isOn ? "true" : "false")}";
            string text;
            do
            {
                var (type, message) = await ReceiveNextAsync(socket);
                text = type == WebSocketMessageType.Text ? Encoding.UTF8.GetString(message) : "";
            }
            while (!text.StartsWith("{\"toggle\":", StringComparison.Ordinal) || !text.Contains(expected, StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Session_ShowsTheAppsNotificationOnThePage_WhoseTapOpensItsPage()
    {
        // Arrange
        var options = new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false };
        await using var server = WatchiousPreview.Start(
            () => WatchiousApp.CreateBuilder().UseWatchiousApp<ReminderPage>().AddRoute<StaticPage>("/charger").Build(),
            options);
        await server.StartAsync(TestContext.Current.CancellationToken);
        using var socket = await ConnectAsync(server, "platform=wearos");
        var tree = new HostTree();
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));

        // Act
        await ClickAsync(socket, tree, "Remind");
        var shown = JsonDocument.Parse(await ReceiveAsync(socket, WebSocketMessageType.Text)).RootElement.GetProperty("notification");
        await SendAsync(socket, new { notification = new { id = shown.GetProperty("id").GetInt32() } });
        var gone = Encoding.UTF8.GetString(await ReceiveAsync(socket, WebSocketMessageType.Text));
        tree.Apply(Patch.ReadAll(await ReceiveAsync(socket)));

        // Assert
        shown.GetProperty("title").GetString().ShouldBe("Charge the watch");
        gone.ShouldBe("""{"goneNotification":3}""");
        tree.Root.Descendants().Where(node => node.Type == "Page").Select(page => page.Attribute("Route")).ShouldBe(["/", "/charger"]);
    }

    private static async Task<ClientWebSocket> OpenAsync(WebApplication server, string query)
    {
        var socket = new ClientWebSocket();
        var sessionUrl = new Uri(server.Urls.First().Replace("http://", "ws://", StringComparison.Ordinal) + "/session?" + query);
        await socket.ConnectAsync(sessionUrl, TestContext.Current.CancellationToken);
        return socket;
    }

    // Past the first message, which names the app's languages.
    private static async Task<ClientWebSocket> ConnectAsync(WebApplication server, string query)
    {
        var socket = await OpenAsync(server, query);
        await ReceiveAsync(socket, WebSocketMessageType.Text);
        return socket;
    }

    // Past the sample's complications, cards, toggles and app intents, which come whenever its services have them.
    private static async Task<byte[]> ReceiveAsync(ClientWebSocket socket, WebSocketMessageType type = WebSocketMessageType.Binary)
    {
        string[] fromServices = ["{\"complication\":", "{\"card\":", "{\"toggle\":", "{\"appIntents\":"];
        while (true)
        {
            var (receivedType, message) = await ReceiveNextAsync(socket);
            var text = receivedType == WebSocketMessageType.Text ? Encoding.UTF8.GetString(message) : "";
            if (!fromServices.Any(start => text.StartsWith(start, StringComparison.Ordinal)))
            {
                receivedType.ShouldBe(type, text);
                return message;
            }
        }
    }

    private static async Task<(WebSocketMessageType Type, byte[] Message)> ReceiveNextAsync(ClientWebSocket socket)
    {
        using var message = new MemoryStream();
        var buffer = new byte[8192];
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        WebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(buffer, timeout.Token);
            message.Write(buffer, 0, result.Count);
        }
        while (!result.EndOfMessage);

        return (result.MessageType, message.ToArray());
    }

    private static Task ClickAsync(ClientWebSocket socket, HostTree tree, string buttonText)
    {
        var button = tree.Root.Descendants().Last(node => node.Type == "Button" && node.Content == buttonText);
        return SendAsync(socket, new { id = button.Events["click"], name = "click" });
    }

    private static Task SendAsync(ClientWebSocket socket, object message)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(message);
        return socket.SendAsync(json, WebSocketMessageType.Text, endOfMessage: true, TestContext.Current.CancellationToken);
    }
}
