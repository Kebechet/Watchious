using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Core.Tests.Pages;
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
        var reportedEvent = await ReceiveTextAsync(page, mirror);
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
        var log = await ReceiveTextAsync(page, new HostTree());

        // Assert
        log.ShouldBe("""{"log":{"level":"Information","category":"Watchious.Core.Tests.Pages.LoggingPage","message":"The page was opened."}}""");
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
        var status = await ReceiveTextAsync(page, new HostTree(), includeStatus: true);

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

    private static async Task<string> ReceiveTextAsync(ClientWebSocket socket, HostTree mirror, bool includeStatus = false)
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
            if (includeStatus || !text.Contains("\"status\"", StringComparison.Ordinal))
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
