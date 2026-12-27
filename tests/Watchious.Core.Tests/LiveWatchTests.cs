using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Shouldly;
using Watchious.Essentials;
using Watchious.Preview;
using Watchious.Samples.Counter;
using Xunit;

namespace Watchious.Core.Tests;

// The watch APIs in live mode: the live host's watch tells what the app asks, and does what the app calls.
public class LiveWatchTests
{
    private const string Token = "0123456789abcdef0123456789abcdef";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task App_GetsTheWatchsOwnValues_AndTheirChanges()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = CreateClient(server);
        var watch = new { settings = new { battery = "64", charging = "true", batteryState = "NotCharging", powerSource = "Usb", heat = "Fair" } };
        var host = await FakeLiveHost.StartAsync(http, "wearos", "/power", watch, cancellationToken);
        await host.ReceiveUntilAsync(() => host.Shows("NotCharging"), cancellationToken);
        var first = ReadValues(host);

        // Act
        await host.SendAsync(new { settings = new { charging = "false", batteryState = "Discharging", powerSource = "Battery" } }, cancellationToken);
        await host.ReceiveUntilAsync(() => host.Shows("Discharging"), cancellationToken);

        // Assert
        first["Source"].ShouldBe("Usb");
        first["Heat"].ShouldBe("Fair");
        ReadValues(host)["Source"].ShouldBe("Battery");
        ReadValues(host)["Level"].ShouldBe(first["Level"]);
    }

    // https://github.com/Kebechet/Watchious/issues/146
    [Fact]
    public async Task ExtraButtons_AreTheWatchsOwn_UntilThePageSimulatesTheWatch()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = CreateClient(server);
        using var page = await OpenPageAsync(server, cancellationToken);
        var watch = new
        {
            device = new { isVirtual = false, hardwareButtons = new[] { new { button = 1, label = "Unten rechts", x = 212.5, y = 170.0 } } },
            settings = new { buttons = "1" },
            features = new[] { "HardwareButtons" },
        };
        var host = await FakeLiveHost.StartAsync(http, "wearos", "/hardware", watch, cancellationToken);

        // Act & Assert
        await host.ReceiveUntilAsync(() => host.Shows("Unten rechts"), cancellationToken);
        await host.SendAsync(new { button = "Stem2" }, cancellationToken);
        await host.ReceiveUntilAsync(() => ReadValues(host)["Laps"] == "1", cancellationToken);
        ReadValues(host).ShouldNotContainKey("Stem1");

        await SendAsync(page, """{"settings":{"simulated":"true","buttons":"3"}}""", cancellationToken);
        await SendAsync(page, """{"button":"Stem3"}""", cancellationToken);
        await host.ReceiveUntilAsync(() => ReadValues(host)["Laps"] == "2", cancellationToken);
        ReadValues(host)["Stem3"].ShouldBe("Center left");
    }

    [Fact]
    public async Task ExtraButtons_OfARealWatchWithoutAny_AreNotSimulated()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = CreateClient(server);
        var watch = new { device = new { isVirtual = false }, settings = new { buttons = "0" } };

        // Act
        var host = await FakeLiveHost.StartAsync(http, "wearos", "/hardware", watch, cancellationToken);

        // Assert
        await host.ReceiveUntilAsync(() => host.Shows("This watch has none"), cancellationToken);
    }

    [Fact]
    public async Task Page_ChangesOnlyWhatTheWatchDoesntTell_UntilItSimulatesTheWatch()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = CreateClient(server);
        using var page = await OpenPageAsync(server, cancellationToken);
        var host = await FakeLiveHost.StartAsync(http, "wearos", "/power", new { settings = new { heat = "Fair" } }, cancellationToken);
        await host.ReceiveUntilAsync(() => host.Shows("Fair"), cancellationToken);

        // Act & Assert
        await SendAsync(page, """{"settings":{"heat":"Critical","powerSaving":"true"}}""", cancellationToken);
        await host.ReceiveUntilAsync(() => host.Shows("On"), cancellationToken);
        host.Shows("Fair").ShouldBeTrue();

        await SendAsync(page, """{"settings":{"simulated":"true"}}""", cancellationToken);
        await host.ReceiveUntilAsync(() => host.Shows("Critical"), cancellationToken);

        await SendAsync(page, """{"settings":{"simulated":"false"}}""", cancellationToken);
        await host.ReceiveUntilAsync(() => host.Shows("Fair"), cancellationToken);
    }

    [Fact]
    public async Task Page_IsToldWhatTheWatchSaysItself()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = CreateClient(server);
        using var page = await OpenPageAsync(server, cancellationToken);

        // Act
        var host = await FakeLiveHost.StartAsync(http, "watchos", "/power", new { settings = new { heat = "Fair" } }, cancellationToken);
        var atTheStart = await ReceiveToldAsync(page, told => told.EnumerateObject().Any(), cancellationToken);
        await host.SendAsync(new { settings = new { battery = "12" } }, cancellationToken);
        var later = await ReceiveToldAsync(page, told => told.TryGetProperty("battery", out _), cancellationToken);
        await SendAsync(page, """{"settings":{"simulated":"true"}}""", cancellationToken);
        var simulated = await ReceiveToldAsync(page, told => !told.EnumerateObject().Any(), cancellationToken);

        // Assert
        atTheStart.ShouldBe("""{"heat":"Fair"}""");
        JsonDocument.Parse(later).RootElement.GetProperty("battery").GetString().ShouldBe("12");
        simulated.ShouldBe("{}");
    }

    // One that was stopped counts for another minute.
    [Fact]
    public async Task Page_ShowsTheNewestWatch_WhenThereAreSeveral()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = CreateClient(server);
        using var page = await OpenPageAsync(server, cancellationToken);
        string[] levels = ["10", "20", "30", "40", "50", "60"];
        foreach (var level in levels)
        {
            await FakeLiveHost.StartAsync(http, "watchos", "/power", new { settings = new { battery = level } }, cancellationToken);
        }

        // Act
        var shown = await ReceiveToldAsync(page, _ => true, cancellationToken, watches: levels.Length);

        // Assert
        shown.ShouldBe("""{"battery":"60"}""");
    }

    [Fact]
    public async Task Haptic_IsPlayedOnTheWatch()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = CreateClient(server);
        var host = await FakeLiveHost.StartAsync(http, "wearos", "/haptics", watch: null, cancellationToken);
        await host.ReceiveUntilAsync(() => host.Shows("Failure"), cancellationToken);

        // Act
        await host.ClickAsync(FindButton(host, "Failure"), cancellationToken);
        await host.ClickAsync(FindButton(host, "Vibrate 1 s"), cancellationToken);
        await host.ReceiveUntilAsync(() => host.Calls.Count == 2, cancellationToken);

        // Assert
        host.Calls.Select(call => call.GetRawText()).ShouldBe([
            """{"call":"haptics.play","arguments":{"feedback":2,"steps":[{"primitive":2,"delay":0},{"primitive":2,"delay":100}],"rhythm":[0,150,80,150,80,150]}}""",
            """{"call":"vibration.start","arguments":{"milliseconds":1000}}""",
        ]);
    }

    [Fact]
    public async Task Ambient_IsObserved_OnlyByAnAppThatUsesIt()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = CreateClient(server);
        var host = await FakeLiveHost.StartAsync(http, "wearos", "/haptics", watch: null, cancellationToken);
        await host.ReceiveUntilAsync(() => host.Shows("Failure"), cancellationToken);
        var before = host.Calls.Count;

        // Act
        await host.SendAsync(new { route = "/dimmed" }, cancellationToken);
        await host.ReceiveUntilAsync(() => host.Calls.Count > before, cancellationToken);

        // Assert
        before.ShouldBe(0);
        host.Calls[0].GetProperty("call").GetString().ShouldBe("ambient.observe");
    }

    [Fact]
    public async Task DeviceInfo_IsTheWatchs()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(cancellationToken);
        using var http = CreateClient(server);
        var watch = new
        {
            device = new { manufacturer = "Apple", model = "Watch7,1", name = "Apple Watch", systemVersion = "27", isVirtual = false, wristSide = "Right", crownSide = "Left" },
        };

        // Act
        var host = await FakeLiveHost.StartAsync(http, "watchos", "/device", watch, cancellationToken);
        await host.ReceiveUntilAsync(() => host.Shows("Apple Watch7,1"), cancellationToken);

        // Assert
        host.Shows("Apple Watch").ShouldBeTrue();
        host.Shows("OS 27.0").ShouldBeTrue();
        host.Shows("Right wrist, crown on the Left").ShouldBeTrue();
    }

    [Fact]
    public async Task App_ThatEnded_NoLongerSendsCalls()
    {
        // Arrange
        var live = new LiveWatch();
        var watch = new PreviewWatch(PreviewPlatform.WearOS) { Live = live };
        var run = AppRun.Start(CounterApp.CreateWatchiousApp, watch, sessionDuration: null, isForPage: false);
        var whileItRan = ReadSubscribers(live);

        // Act
        await run.DisposeAsync();

        // Assert
        whileItRan.ShouldNotBeNull();
        ReadSubscribers(live).ShouldBeNull();
        live.Announce("Nobody hears it");
    }

    [Theory]
    [InlineData("Charging", "50", "Charging")]
    [InlineData("Charging", "100", "Full")]
    [InlineData("NotCharging", "100", "NotCharging")]
    public void Battery_OnACharger_IsFullOnlyWhileItWouldCharge(string state, string percent, string expected)
    {
        // Arrange
        var values = new Dictionary<string, string> { ["batteryState"] = state, ["battery"] = percent, ["powerSource"] = "Wireless", ["charging"] = "true" };
        var watch = new PreviewWatch(PreviewPlatform.WearOS) { Settings = PreviewSettings.Default.With(values) };
        using var battery = new PreviewBattery(watch, TestWatchEvents.Unguarded);

        // Act & Assert
        battery.State.ShouldBe(Enum.Parse<BatteryState>(expected));
        battery.PowerSource.ShouldBe(BatteryPowerSource.Wireless);
    }

    private static object? ReadSubscribers(LiveWatch live)
    {
        return typeof(LiveWatch).GetField(nameof(LiveWatch.Called), BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(live);
    }

    private static Dictionary<string, string?> ReadValues(FakeLiveHost host)
    {
        return host.Mirror.Root.Descendants().Where(node => node.Type == "LabeledContent")
            .ToDictionary(node => node.Attribute("Text")!, node => node.Attribute("Value"));
    }

    private static UiNode FindButton(FakeLiveHost host, string text)
    {
        return host.Mirror.Root.Descendants().Single(node => node.Type == "Button" && node.Content == text);
    }

    private static HttpClient CreateClient(WebApplication server)
    {
        return new HttpClient { BaseAddress = new Uri($"{server.Urls.First()}/{Token}/") };
    }

    private static async Task<WebApplication> StartServerAsync(CancellationToken cancellationToken)
    {
        var server = WatchiousLive.Start(CounterApp.CreateWatchiousApp, new WatchiousLiveOptions { Url = "http://127.0.0.1:0", AccessToken = Token });
        await server.StartAsync(cancellationToken);
        return server;
    }

    private static async Task<ClientWebSocket> OpenPageAsync(WebApplication server, CancellationToken cancellationToken)
    {
        var page = new ClientWebSocket();
        await page.ConnectAsync(new Uri($"{server.Urls.First().Replace("http://", "ws://", StringComparison.Ordinal)}/{Token}/live/page"), cancellationToken);
        return page;
    }

    private static Task SendAsync(ClientWebSocket page, string json, CancellationToken cancellationToken)
    {
        return page.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
    }

    private static async Task<string> ReceiveToldAsync(ClientWebSocket page, Func<JsonElement, bool> isIt, CancellationToken cancellationToken, int watches = 1)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Patience);
        var buffer = new byte[8192];
        while (true)
        {
            var result = await page.ReceiveAsync(buffer, timeout.Token);
            var message = JsonDocument.Parse(buffer.AsMemory(0, result.Count)).RootElement;
            if (message.TryGetProperty("told", out var told) && message.GetProperty("watches").GetInt32() == watches && isIt(told))
            {
                return told.GetRawText();
            }
        }
    }
}
