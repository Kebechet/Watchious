using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Shouldly;
using Watchious.Controls;
using Watchious.Glance;
using Watchious.Hosting;
using Watchious.Navigation;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

// What Hot Reload changes is counted for the whole process.
[CollectionDefinition(nameof(HotReloadTests), DisableParallelization = true)]
[Collection(nameof(HotReloadTests))]
public class HotReloadTests
{
    [Fact]
    public void Routes_AreReadAgain_OnlyAfterTheCodeChanged()
    {
        // Arrange
        List<PageRoute> pages = [new(RouteTemplate.Parse("/trip/{Name}"), typeof(ChangedPage))];
        var table = new RouteTable(() => pages);
        var before = table.Routes;
        pages.Add(new PageRoute(RouteTemplate.Parse("/trip/new"), typeof(ChangedPage)));

        // Act
        var unchanged = table.Routes;
        HotReload.ClearCache(null);
        var changed = table.Routes;

        // Assert
        before.Count.ShouldBe(1);
        unchanged.ShouldBeSameAs(before);
        changed.Select(route => route.Template.Template).ShouldBe(["/trip/new", "/trip/{Name}"]);
    }

    [Fact]
    public async Task ErrorBoundary_AfterTheCodeChanged_ShowsItsContentAgain()
    {
        // Arrange
        ChangedPage.Fails = true;
        var host = new RecordingHost();
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<ChangedPage>().Build();
        await app.StartAsync(host);
        var failed = Texts(host);
        ChangedPage.Fails = false;

        // Act
        await RenderPageAsync(app, host);
        var unchanged = Texts(host);
        HotReload.ClearCache(null);
        await RenderPageAsync(app, host);

        // Assert
        failed.ShouldBe(["Failed"]);
        unchanged.ShouldBe(["Failed"]);
        Texts(host).ShouldBe(["Content"]);
    }

    [Fact]
    public async Task Complication_AfterTheCodeChanged_ShowsWhatItsClassSaysNow()
    {
        // Arrange
        var text = "before";
        var watch = new FakeGlanceSurface();
        await using var services = ComplicationTests.CreateServices(("steps", () => [new ComplicationEntry(text)]));
        using var complications = new Complications(services, watch, declarations: null);
        await complications.StartAsync(TestContext.Current.CancellationToken);
        await GlanceFakes.WaitUntilAsync(() => watch.Updates == 1);
        text = "after";

        // Act
        GlanceHotReload.UpdateApplication(null);

        // Assert
        await GlanceFakes.WaitUntilAsync(() => watch.Updates == 2);
        ComplicationData.Read(watch.Shown["steps"])!.Entries.Single().Text.Text.ShouldBe("after");
    }

    [Fact]
    public async Task Complication_OfAnAppThatHasEnded_IsNotAsked()
    {
        // Arrange
        var watch = new FakeGlanceSurface();
        var services = ComplicationTests.CreateServices(("steps", () => [new ComplicationEntry("12")]));
        var complications = new Complications(services, watch, declarations: null);
        await complications.StartAsync(TestContext.Current.CancellationToken);
        await GlanceFakes.WaitUntilAsync(() => watch.Updates == 1);
        complications.Dispose();
        await services.DisposeAsync();

        // Act and assert
        Should.NotThrow(() => GlanceHotReload.UpdateApplication(null));
        watch.Updates.ShouldBe(1);
    }

    [Fact]
    public async Task RunningCode_IsAnother_AfterTheCodeChanged()
    {
        // Arrange
        await using var server = await StartPreviewAsync(() => WatchiousApp.CreateBuilder().UseWatchiousApp<ChangedPage>().Build());
        using var client = new HttpClient { BaseAddress = new Uri(server.Urls.First()) };
        var before = await client.GetStringAsync("/running-code", TestContext.Current.CancellationToken);

        // Act
        var unchanged = await client.GetStringAsync("/running-code", TestContext.Current.CancellationToken);
        RunningCode.UpdateApplication(null);
        var changed = await client.GetStringAsync("/running-code", TestContext.Current.CancellationToken);

        // Assert
        unchanged.ShouldBe(before);
        changed.ShouldNotBe(before);
    }

    [Fact]
    public async Task PreviewSession_OfAnAppThatCantStart_SaysWhy()
    {
        // Arrange
        await using var server = await StartPreviewAsync(() => throw new InvalidOperationException("No such service"));
        using var socket = new ClientWebSocket();
        var address = server.Urls.First().Replace("http://", "ws://", StringComparison.Ordinal) + "/session?platform=wearos";
        await socket.ConnectAsync(new Uri(address), TestContext.Current.CancellationToken);
        var buffer = new byte[16384];

        // Act
        var message = await socket.ReceiveAsync(buffer, TestContext.Current.CancellationToken);
        var end = await socket.ReceiveAsync(new byte[1], TestContext.Current.CancellationToken);

        // Assert
        Encoding.UTF8.GetString(buffer, 0, message.Count).ShouldStartWith("""{"error":"System.InvalidOperationException: No such service""");
        end.MessageType.ShouldBe(WebSocketMessageType.Close);
    }

    private static async Task<Microsoft.AspNetCore.Builder.WebApplication> StartPreviewAsync(Func<WatchiousApp> createApp)
    {
        var server = WatchiousPreview.Start(createApp, new WatchiousPreviewOptions { Url = "http://127.0.0.1:0", OpenBrowser = false });
        await server.StartAsync(TestContext.Current.CancellationToken);
        return server;
    }

    private static Task RenderPageAsync(WatchiousApp app, RecordingHost host)
    {
        return app.DispatchEventAsync(host.Button("Render").Events["click"], "click", null);
    }

    private static List<string> Texts(RecordingHost host)
    {
        return host.LastTree.Descendants().Where(node => node.Type == "Label").Select(node => node.Content!).ToList();
    }

    private sealed class ChangedPage : PageBase
    {
        public static bool Fails { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Button>(0);
            builder.AddComponentParameter(1, nameof(Button.Text), "Render");
            builder.AddComponentParameter(2, nameof(Button.OnClick), EventCallback.Factory.Create(this, () => { }));
            builder.CloseComponent();
            builder.OpenComponent<ErrorBoundary>(3);
            builder.AddComponentParameter(4, nameof(ErrorBoundary.ChildContent), (RenderFragment)(content => AddLabel(content, Fails ? throw new InvalidOperationException("Broken") : "Content")));
            builder.AddComponentParameter(5, nameof(ErrorBoundary.ErrorContent), (RenderFragment<Exception>)(_ => error => AddLabel(error, "Failed")));
            builder.CloseComponent();
        }

        private static void AddLabel(RenderTreeBuilder builder, string text)
        {
            builder.OpenComponent<Label>(0);
            builder.AddComponentParameter(1, nameof(Label.ChildContent), (RenderFragment)(content => content.AddContent(0, text)));
            builder.CloseComponent();
        }
    }
}
