using System.Diagnostics;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SkiaSharp;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// The app runs in the test's process, but calls the RemoteWatch over HTTP as one on a watch does.
public class RemoteWatchTests
{
    [Fact]
    public async Task Tap_OnTheCounterButton_Counts()
    {
        // Arrange
        var app = new AppInThisProcess(SampleApp.Create);
        await using var watch = await RemoteWatch.StartAsync(app, cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await watch.Find<Button>("+1").TapAsync();

        // Assert
        watch.Find<Label>("Count: 1").IsShown.ShouldBeTrue();
        watch.Route.ShouldBe("/");
        app.Host.LastTree.Descendants().ShouldContain(node => node.Content == "Count: 1");
    }

    [Fact]
    public async Task Dialog_IsAnswered()
    {
        // Arrange
        await using var watch = await RemoteWatch.StartAsync(
            new AppInThisProcess(SampleApp.Create),
            new RemoteWatchOptions { Route = "/dialogs" },
            TestContext.Current.CancellationToken);

        // Act
        await watch.Find<Button>("Rename").TapAsync();
        await watch.Find<TextField>().EnterTextAsync("Evening run");
        await watch.Find<Button>("Save").TapAsync();

        // Assert
        watch.FindAll<Label>().Select(label => label.Text).ShouldBe(["Evening run", "Renamed"]);
    }

    // Its page doesn't bind the SelectedIndex, so nothing but the control's own answer turns the tabs on the watch.
    [Fact]
    public async Task Tabs_AreTurned()
    {
        // Arrange
        await using var watch = await RemoteWatch.StartAsync(
            new AppInThisProcess(() => WatchiousApp.CreateBuilder().UseWatchiousApp<TabsPage>().Build()),
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await watch.Find<TabView>().SwipeAsync(SwipeDirection.Up);

        // Assert
        watch.FindAll<Label>().Select(label => label.Text).ShouldBe(["Second"]);
    }

    [Fact]
    public async Task ScrollTo_ARowThatTakesLongToLoad_WaitsForIt()
    {
        // Arrange
        var history = new HistoryState { Walks = [.. Enumerable.Range(1, 20).Select(HistoryState.CreateWalk)] };
        history.OnLoadMore = async () =>
        {
            await Task.Delay(300);
            history.Walks.AddRange(Enumerable.Range(history.Walks.Count + 1, history.Walks.Count < 60 ? 20 : 0).Select(HistoryState.CreateWalk));
        };
        await using var watch = await RemoteWatch.StartAsync(
            new AppInThisProcess(() =>
            {
                var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<VirtualizePage>();
                builder.Services.AddSingleton(history);
                return builder.Build();
            }),
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var row = await watch.ScrollToAsync<Label>("Walk 55", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        row.IsShown.ShouldBeTrue();
        await Should.ThrowAsync<ControlNotFoundException>(
            () => watch.ScrollToAsync<Label>("Run", cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task OpenRoute_WithoutSuchAPage_Throws()
    {
        // Arrange
        await using var watch = await RemoteWatch.StartAsync(
            new AppInThisProcess(SampleApp.Create), cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await watch.OpenRouteAsync("/goals");
        var exception = await Should.ThrowAsync<ArgumentException>(() => watch.OpenRouteAsync("/nowhere"));

        // Assert
        exception.Message.ShouldStartWith("The app has no page for /nowhere.");
        watch.Route.ShouldBe("/goals");
        await watch.GoBackAsync();
        watch.Route.ShouldBe("/");
    }

    [Fact]
    public async Task Tap_OnAControlThatIsDrawnAnewAllTheTime_IsHandled()
    {
        // Arrange
        await using var watch = await RemoteWatch.StartAsync(
            new AppInThisProcess(() => WatchiousApp.CreateBuilder().UseWatchiousApp<RestlessPage>().Build()),
            cancellationToken: TestContext.Current.CancellationToken);
        var button = watch.Find<Button>();

        // Act
        for (var tap = 0; tap < 50; tap++)
        {
            await button.TapAsync();
        }

        // Assert
        watch.Find<Label>().Text.ShouldBe("50 taps");
    }

    // A real watch draws on its own thread, and a test looks at what the user sees.
    [Fact]
    public async Task Tap_WaitsUntilTheWatchShowsTheResult()
    {
        // Arrange
        var host = new DeferredHost();
        using var stopping = new CancellationTokenSource();
        var isDrawing = true;
        var drawing = Task.Run(async () =>
        {
            while (!stopping.IsCancellationRequested)
            {
                if (Volatile.Read(ref isDrawing))
                {
                    host.ApplyPending();
                }

                await Task.Delay(5);
            }
        }, TestContext.Current.CancellationToken);
        await using var watch = await RemoteWatch.StartAsync(new AppInThisProcess(SampleApp.Create, host), cancellationToken: TestContext.Current.CancellationToken);
        Volatile.Write(ref isDrawing, false);

        // Act
        var tap = watch.Find<Button>("+1").TapAsync();
        await host.WaitForBatchAsync();
        await Task.Delay(300, TestContext.Current.CancellationToken);
        var isDoneTooEarly = tap.IsCompleted;
        Volatile.Write(ref isDrawing, true);
        await tap;

        // Assert
        isDoneTooEarly.ShouldBeFalse();
        await stopping.CancelAsync();
        await drawing;
    }

    [Fact]
    public async Task AppError_FailsTheTest()
    {
        // Arrange
        await using var watch = await RemoteWatch.StartAsync(
            new AppInThisProcess(SampleApp.Create), new RemoteWatchOptions { Route = "/errors" }, TestContext.Current.CancellationToken);

        // Act
        var exception = await Should.ThrowAsync<AppErrorException>(() => watch.Find<Button>("Throw").TapAsync());

        // Assert
        exception.Message.ShouldBe("The app threw an exception: System.InvalidOperationException: The button threw.");
        exception.InnerException.ShouldBeOfType<RemoteAppException>().ToString().ShouldContain("ErrorsPage");
    }

    [Fact]
    public async Task AppError_ThatThePageShows_IsInErrors()
    {
        // Arrange
        await using var watch = await RemoteWatch.StartAsync(
            new AppInThisProcess(SampleApp.Create),
            new RemoteWatchOptions { Route = "/errors", ThrowsAppErrors = false },
            TestContext.Current.CancellationToken);

        // Act
        await watch.Find<Button>("Throw in a part").TapAsync();

        // Assert
        watch.Find<Label>("Only this part failed").IsShown.ShouldBeTrue();
        watch.Errors.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Log_HasTheAppsLines()
    {
        // Arrange
        await using var watch = await RemoteWatch.StartAsync(
            new AppInThisProcess(() => WatchiousApp.CreateBuilder().UseWatchiousApp<Pages.LoggingPage>().Build()),
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        watch.Log.ShouldContain("Information Watchious.Core.Tests.Pages.LoggingPage: The page was opened.");
    }

    [Fact]
    public async Task Start_OfAnAppThatDoesNotCall_SaysWhy()
    {
        // Arrange
        var app = new AppInThisProcess(SampleApp.Create) { DoesCall = false };

        // Act
        var exception = await Should.ThrowAsync<TimeoutException>(() => RemoteWatch.StartAsync(
            app, new RemoteWatchOptions { StartTimeout = TimeSpan.FromMilliseconds(200) }, TestContext.Current.CancellationToken));

        // Assert
        exception.Message.ShouldBe("The test's app was started, but didn't call back within 0.2 s. Only a Debug build does so.");
        app.IsStopped.ShouldBeTrue();
    }

    [Fact]
    public async Task Start_OfAnAppThatStopsCallingBeforeItsFirstPage_SaysSo()
    {
        // Arrange
        var app = new AppThatOnlyCalls();

        // Act
        var exception = await Should.ThrowAsync<TimeoutException>(() => RemoteWatch.StartAsync(
            app, new RemoteWatchOptions { StartTimeout = TimeSpan.FromSeconds(2) }, TestContext.Current.CancellationToken));

        // Assert
        exception.Message.ShouldBe("The test's app was started and called, but then stopped calling, before its first page was there. Its log on the watch may say why.");
    }

    [Fact]
    public async Task Tap_InAnAppThatHasEnded_Throws()
    {
        // Arrange
        var app = new AppInThisProcess(SampleApp.Create);
        await using var watch = await RemoteWatch.StartAsync(app, cancellationToken: TestContext.Current.CancellationToken);
        var button = watch.Find<Button>("+1");
        await app.EndAsync();

        // Act
        var watchTime = Stopwatch.StartNew();
        var exception = await Should.ThrowAsync<InvalidOperationException>(async () =>
        {
            while (watchTime.Elapsed < TimeSpan.FromSeconds(5))
            {
                await button.TapAsync();
            }
        });

        // Assert
        exception.Message.ShouldStartWith("The test's app has ended.");
    }

    // As when Wear OS makes the activity anew, for example for another language.
    [Fact]
    public async Task App_OnANewScreen_IsFollowed()
    {
        // Arrange
        var app = new AppInThisProcess(SampleApp.Create);
        await using var watch = await RemoteWatch.StartAsync(app, new RemoteWatchOptions { Route = "/goals" }, TestContext.Current.CancellationToken);
        var oldControl = watch.FindAll()[0];

        // Act
        await app.MoveToANewScreenAsync();
        await watch.WaitUntilAsync(() => !oldControl.IsShown && watch.Route == "/goals", TestContext.Current.CancellationToken);
        await watch.GoBackAsync();
        await watch.Find<Button>("+1").TapAsync();

        // Assert
        watch.Find<Label>("Count: 1").IsShown.ShouldBeTrue();
    }

    [Fact]
    public async Task TakeScreenshot_SavesWhatTheWatchShows()
    {
        // Arrange
        using var screen = new SKBitmap(new SKImageInfo(20, 20, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        screen.Erase(SKColors.Orange);
        var app = new AppInThisProcess(SampleApp.Create) { Screen = screen };
        await using var watch = await RemoteWatch.StartAsync(app, cancellationToken: TestContext.Current.CancellationToken);
        var folder = Path.Combine(Path.GetTempPath(), $"watchious-{Guid.NewGuid():N}");

        // Act
        await watch.TakeScreenshotAsync(Path.Combine(folder, "start.png"), TestContext.Current.CancellationToken);

        // Assert
        using var picture = SKBitmap.Decode(await File.ReadAllBytesAsync(Path.Combine(folder, "start.png"), TestContext.Current.CancellationToken));
        Directory.Delete(folder, recursive: true);
        picture.Pixels.ShouldBe(screen.Pixels);
        picture.Info.AlphaType.ShouldBe(SKAlphaType.Opaque);
    }

    [Fact]
    public async Task TakeScreenshot_AfterAnErrorOfTheApp_Throws()
    {
        // Arrange
        await using var watch = await RemoteWatch.StartAsync(
            new AppInThisProcess(SampleApp.Create),
            new RemoteWatchOptions { Route = "/errors" },
            TestContext.Current.CancellationToken);
        await Should.ThrowAsync<AppErrorException>(() => watch.Find<Button>("Throw").TapAsync());

        // Act
        var take = () => watch.TakeScreenshotAsync("never.png", TestContext.Current.CancellationToken);

        // Assert
        await take.ShouldThrowAsync<AppErrorException>();
    }

    private sealed class AppInThisProcess(Func<WatchiousApp> createApp, IWatchiousHost? host = null) : RemoteApp
    {
        private WatchiousApp? _app;

        public bool DoesCall { get; init; } = true;

        public SKBitmap? Screen { get; init; }

        public bool IsStopped { get; private set; }

        public RecordingHost Host { get; private set; } = new();

        public override string ToString()
        {
            return "The test's app";
        }

        public async Task EndAsync()
        {
            await _app!.DisposeAsync();
        }

        public async Task MoveToANewScreenAsync()
        {
            Host = new RecordingHost();
            await _app!.StartAsync(Host);
        }

        protected internal override Task StartAsync(Uri inspectorUrl, CancellationToken cancellationToken)
        {
            _app = createApp();
            // The test listens there. For localhost, Windows first tries the IPv6 address and gives up after two seconds.
            _app.InspectorUrl = DoesCall ? new UriBuilder(inspectorUrl) { Host = "127.0.0.1" }.Uri : null;
            _ = _app.StartAsync(host ?? Host);
            return Task.CompletedTask;
        }

        protected internal override Task<byte[]> TakeScreenshotAsync(CancellationToken cancellationToken)
        {
            using var png = Screen!.Encode(SKEncodedImageFormat.Png, 100);
            return Task.FromResult(png.ToArray());
        }

        protected internal override async Task StopAsync()
        {
            IsStopped = true;
            if (_app is not null)
            {
                await _app.DisposeAsync();
            }
        }
    }

    private sealed class AppThatOnlyCalls : RemoteApp
    {
        public override string ToString()
        {
            return "The test's app";
        }

        protected internal override async Task StartAsync(Uri inspectorUrl, CancellationToken cancellationToken)
        {
            using var http = new HttpClient();
            var url = new UriBuilder(inspectorUrl) { Host = "127.0.0.1" }.Uri;
            using var started = await http.PostAsync($"{url}/start", null, cancellationToken);
            var session = await started.Content.ReadAsStringAsync(cancellationToken);
            _ = StopSoonAsync($"{url}/stop?session={session}");
        }

        protected internal override Task<byte[]> TakeScreenshotAsync(CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        protected internal override Task StopAsync()
        {
            return Task.CompletedTask;
        }

        // Once the test has seen that it called.
        private static async Task StopSoonAsync(string url)
        {
            await Task.Delay(500);
            using var http = new HttpClient();
            using var stopped = await http.PostAsync(url, null);
        }
    }

    private sealed class TabsPage : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TabView>(0);
            builder.AddComponentParameter(1, nameof(TabView.ChildContent), (RenderFragment)(content =>
            {
                foreach (var text in (string[])["First", "Second"])
                {
                    content.OpenComponent<Tab>(0);
                    content.AddComponentParameter(1, nameof(Tab.ChildContent), (RenderFragment)(tab =>
                    {
                        tab.OpenComponent<Label>(0);
                        tab.AddComponentParameter(1, nameof(Label.ChildContent), (RenderFragment)(label => label.AddContent(0, text)));
                        tab.CloseComponent();
                    }));
                    content.CloseComponent();
                }
            }));
            builder.CloseComponent();
        }
    }

    // Each time it is drawn, its button gets another handler.
    private sealed class RestlessPage : ComponentBase, IDisposable
    {
        private readonly CancellationTokenSource _stopping = new();
        private int _tapCount;

        public void Dispose()
        {
            _stopping.Cancel();
            _stopping.Dispose();
        }

        protected override void OnInitialized()
        {
            _ = DrawAsync(_stopping.Token);
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            var time = Stopwatch.GetTimestamp();
            builder.OpenComponent<Label>(0);
            builder.AddComponentParameter(1, nameof(Label.ChildContent), (RenderFragment)(label => label.AddContent(0, $"{_tapCount} taps")));
            builder.CloseComponent();
            builder.OpenComponent<Button>(2);
            builder.AddComponentParameter(3, nameof(Button.Text), $"{time}");
            builder.AddComponentParameter(4, nameof(Button.OnClick), EventCallback.Factory.Create(this, () => _tapCount += time > 0 ? 1 : 0));
            builder.CloseComponent();
        }

        private async Task DrawAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(1);
                await InvokeAsync(StateHasChanged);
            }
        }
    }
}
