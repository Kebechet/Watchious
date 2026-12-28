using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Essentials;
using Watchious.Hosting;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

public class InspectorTests
{
    private const string Token = "0123456789abcdef0123456789abcdef";

    [Fact]
    public async Task Inspector_MirrorsTheAppAndDispatchesClicksFromThePage()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var options = new WatchiousInspectorOptions { Url = "http://127.0.0.1:0", OpenBrowser = false, AccessToken = Token };
        await using var server = WatchiousInspector.Start(options);
        await server.StartAsync(cancellationToken);
        var baseUrl = $"{server.Urls.First()}/{Token}";

        var nativeHost = new RecordingHost();
        await using var app = SampleApp.Create();
        app.InspectorUrl = new Uri(baseUrl + "/inspector/app");
        await app.StartAsync(nativeHost);

        using var page = new ClientWebSocket();
        await page.ConnectAsync(new Uri(PageUrl(baseUrl)), cancellationToken);
        var mirror = new HostTree();

        // Act
        var firstBatch = await ReceiveUntilBinaryAsync(page, mirror);
        var plusOne = mirror.Root.Descendants().Single(node => node.Type == "Button" && node.Content == "+1");
        var click = JsonSerializer.SerializeToUtf8Bytes(new { id = plusOne.Events["click"], name = "click", value = (string?)null });
        await page.SendAsync(click, WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
        var reportedEvent = await ReceiveTextAsync(page, mirror, "name");
        await ReceiveUntilBinaryAsync(page, mirror);

        // Assert
        firstBatch.ShouldBeTrue();
        reportedEvent.ShouldContain("\"name\":\"click\"");
        mirror.Root.Descendants().ShouldContain(node => node.Content == "Count: 1");
        nativeHost.LastTree.Descendants().ShouldContain(node => node.Content == "Count: 1");
    }

    [Fact]
    public async Task App_WithoutAnInspectorListening_RunsOn()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = SampleApp.Create();
        app.InspectorUrl = new Uri("http://127.0.0.1:9/inspector/app");

        // Act
        await app.StartAsync(host);
        await app.DispatchEventAsync(host.Button("+1").Events["click"], "click", null);

        // Assert
        host.LastTree.Descendants().ShouldContain(node => node.Content == "Count: 1");
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task App_WithoutAnInspectorListening_LogsAWarning()
    {
        // Arrange
        var provider = new RecordingLoggerProvider();
        var builder = WatchiousApp.CreateBuilder();
        builder.Logging.AddProvider(provider);
        await using var app = builder.UseWatchiousApp<LoggingPage>().Build();
        app.InspectorUrl = new Uri("http://127.0.0.1:9/inspector/app");

        // Act
        await app.StartAsync(new RecordingHost());

        // Assert
        var warning = await provider.WaitForAsync(entry => entry.Level == LogLevel.Warning);
        warning.Message.ShouldStartWith("The inspector at http://127.0.0.1:9/inspector/app can't be reached");
    }

    // As on a Mac whose processors are all at work: https://github.com/Kebechet/Watchious/issues/422
    [Fact]
    public async Task Inspector_ThatAnswersLate_StillMirrorsTheApp()
    {
        // Arrange
        var frames = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        await using var inspector = builder.Build();
        inspector.Urls.Add("http://127.0.0.1:0");
        inspector.MapPost("/start", async (CancellationToken cancellationToken) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(12), cancellationToken);
            return "session";
        });
        inspector.MapPost("/messages", async (HttpRequest request) =>
        {
            using var body = new MemoryStream();
            await request.Body.CopyToAsync(body);
            frames.TrySetResult((int)body.Length);
        });
        inspector.MapGet("/events", () => Results.Text("[]"));
        inspector.MapPost("/stop", () => { });
        await inspector.StartAsync(TestContext.Current.CancellationToken);
        await using var app = SampleApp.Create();
        app.InspectorUrl = new Uri(inspector.Urls.Single());

        // Act
        await app.StartAsync(new RecordingHost());
        var size = await frames.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        // Assert
        size.ShouldBeGreaterThan(5);
    }

    [Fact]
    public async Task Inspector_ShowsTheAppsLog()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var options = new WatchiousInspectorOptions { Url = "http://127.0.0.1:0", OpenBrowser = false, AccessToken = Token };
        await using var server = WatchiousInspector.Start(options);
        await server.StartAsync(cancellationToken);
        var baseUrl = $"{server.Urls.First()}/{Token}";
        using var page = new ClientWebSocket();
        await page.ConnectAsync(new Uri(PageUrl(baseUrl)), cancellationToken);
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<LoggingPage>().Build();
        app.InspectorUrl = new Uri(baseUrl + "/inspector/app");

        // Act
        await app.StartAsync(new RecordingHost());
        var log = await ReceiveTextAsync(page, new HostTree(), "log");

        // Assert
        log.ShouldBe("""{"log":{"level":"Information","category":"Watchious.Core.Tests.Pages.LoggingPage","message":"The page was opened."}}""");
    }

    [Fact]
    public async Task Inspector_ShowsWhatTheWatchHasOfTheApp_AndUpdatesIt()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var options = new WatchiousInspectorOptions { Url = "http://127.0.0.1:0", OpenBrowser = false, AccessToken = Token };
        await using var server = WatchiousInspector.Start(options);
        await server.StartAsync(cancellationToken);
        var baseUrl = $"{server.Urls.First()}/{Token}";
        using var page = new ClientWebSocket();
        await page.ConnectAsync(new Uri(PageUrl(baseUrl)), cancellationToken);
        IInspectedGlance[] glance = [new FakeInspectedGlance("steps", ["ShortText", "Icon"]), new FakeInspectedGlance("today", types: null)];
        var builder = WatchiousApp.CreateBuilder();
        builder.Services.AddSingleton(glance[0]).AddSingleton(glance[1]);
        var app = builder.UseWatchiousApp<DatePage>().Build();
        app.InspectorUrl = new Uri(baseUrl + "/inspector/app");
        const string Complication = """{"complication":{"id":"steps","platform":"watchos","types":["ShortText","Icon"],"data":"@"},"card":null}""";
        const string Card = """{"complication":null,"card":{"id":"today","platform":"watchos","types":null,"data":"@"}}""";

        // Act
        await app.StartAsync(new RecordingHost());
        string[] atStart = [await ReceiveTextAsync(page, new HostTree(), "card"), await ReceiveTextAsync(page, new HostTree(), "card")];
        await SendAsync("""{"glance":"update"}""");
        string[] updated = [await ReceiveTextAsync(page, new HostTree(), "card"), await ReceiveTextAsync(page, new HostTree(), "card")];
        await SendAsync("""{"glance":"read"}""");
        string[] again = [await ReceiveTextAsync(page, new HostTree(), "card"), await ReceiveTextAsync(page, new HostTree(), "card")];
        await app.DisposeAsync();

        // Assert
        atStart.ShouldBe([Complication.Replace('@', '0'), Card.Replace('@', '0')]);
        updated.ShouldBe([Complication.Replace('@', '1'), Card.Replace('@', '1')]);
        again.ShouldBe(updated);
        glance.ShouldAllBe(contents => contents.Listener == null);

        Task SendAsync(string message)
        {
            return page.SendAsync(Encoding.UTF8.GetBytes(message), WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
        }
    }

    [Fact]
    public async Task RouteFromThePage_OpensItsPage()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var options = new WatchiousInspectorOptions { Url = "http://127.0.0.1:0", OpenBrowser = false, AccessToken = Token };
        await using var server = WatchiousInspector.Start(options);
        await server.StartAsync(cancellationToken);
        var baseUrl = $"{server.Urls.First()}/{Token}";
        var host = new RecordingHost();
        await using var app = SampleApp.Create();
        app.InspectorUrl = new Uri(baseUrl + "/inspector/app");
        await app.StartAsync(host);
        using var page = new ClientWebSocket();
        await page.ConnectAsync(new Uri(PageUrl(baseUrl)), cancellationToken);
        await ReceiveUntilBinaryAsync(page, new HostTree());

        // Act
        await page.SendAsync("""{"route":"/break"}"""u8.ToArray(), WebSocketMessageType.Text, endOfMessage: true, cancellationToken);

        // Assert
        await GlanceFakes.WaitUntilAsync(() => host.LastTree.Descendants().Any(node => node.Type == "Button" && node.Content == "15 min"));
    }

    [Fact]
    public async Task App_WhenDisposed_LeavesThePageWaiting()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var options = new WatchiousInspectorOptions { Url = "http://127.0.0.1:0", OpenBrowser = false, AccessToken = Token };
        await using var server = WatchiousInspector.Start(options);
        await server.StartAsync(cancellationToken);
        var baseUrl = $"{server.Urls.First()}/{Token}";
        var app = SampleApp.Create();
        app.InspectorUrl = new Uri(baseUrl + "/inspector/app");
        await app.StartAsync(new RecordingHost());
        using var page = new ClientWebSocket();
        await page.ConnectAsync(new Uri(PageUrl(baseUrl)), cancellationToken);
        await ReceiveUntilBinaryAsync(page, new HostTree());

        // Act
        await app.DisposeAsync();
        var status = await ReceiveTextAsync(page, new HostTree(), "status");

        // Assert
        status.ShouldBe("""{"status":"waiting"}""");
    }

    [Fact]
    public async Task PageMessage_ThatIsNotAJsonObject_IsNotSentToTheApp()
    {
        // Arrange
        var relay = new InspectorRelay();
        var session = relay.StartApp();

        // Act
        relay.EnqueueFromPage("{\"id\":"u8.ToArray());
        relay.EnqueueFromPage("\"click\""u8.ToArray());
        relay.EnqueueFromPage("""{"id":7,"name":"click","value":null}"""u8.ToArray());
        var events = await relay.TakeEventsAsync(session, TestContext.Current.CancellationToken);

        // Assert
        events.ShouldNotBeNull();
        using var json = JsonDocument.Parse(events);
        json.RootElement.GetArrayLength().ShouldBe(1);
        json.RootElement[0].GetProperty("id").GetInt32().ShouldBe(7);
    }

    private static string PageUrl(string baseUrl)
    {
        return baseUrl.Replace("http://", "ws://", StringComparison.Ordinal) + "/inspector/page";
    }

    private static async Task<bool> ReceiveUntilBinaryAsync(ClientWebSocket socket, HostTree mirror)
    {
        while (true)
        {
            var (bytes, type) = await ReceiveAsync(socket);
            if (type == WebSocketMessageType.Binary)
            {
                mirror.Apply(Patch.ReadAll(bytes));
                return true;
            }
        }
    }

    // The next one with the property.
    private static async Task<string> ReceiveTextAsync(ClientWebSocket socket, HostTree mirror, string property)
    {
        while (true)
        {
            var (bytes, type) = await ReceiveAsync(socket);
            if (type == WebSocketMessageType.Binary)
            {
                mirror.Apply(Patch.ReadAll(bytes));
                continue;
            }

            var text = Encoding.UTF8.GetString(bytes);
            if (text.Contains($"\"{property}\":", StringComparison.Ordinal))
            {
                return text;
            }
        }
    }

    private static async Task<(byte[] Bytes, WebSocketMessageType Type)> ReceiveAsync(ClientWebSocket socket)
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

        return (message.ToArray(), result.MessageType);
    }
}
