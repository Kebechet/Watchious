using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Navigation;
using Xunit;

namespace Watchious.Core.Tests;

// A page that something outside the app asks for: a tapped notification, a running workout, a link.
public class LaunchRouteTests
{
    [Fact]
    public async Task RouteBeforeTheStart_OpensOnceTheRootPageIsRendered()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp();

        // Act
        await app.OpenRouteAsync("/detail/7");
        await app.StartAsync(host);

        // Assert
        Stack(app).ShouldBe(["/", "/detail/7"]);
        host.Batches.Count.ShouldBe(2);
        host.Batches[0].ShouldNotContain(patch => patch.Value == "/detail/7");
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task RouteWhileTheRootPageStillLoads_DoesNotWaitForItsData()
    {
        // Arrange
        var loading = new TaskCompletionSource();
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<LoadingPage>().AddRoute<DetailPage>("/detail/{Id:int}");
        builder.Services.AddSingleton(loading);
        await using var app = builder.Build();
        await app.OpenRouteAsync("/detail/7");

        // Act
        var start = app.StartAsync(new RecordingHost());

        // Assert
        Stack(app).ShouldBe(["/", "/detail/7"]);
        start.IsCompleted.ShouldBeFalse();
        loading.SetResult();
        await start;
    }

    [Fact]
    public async Task Route_GoesBackToTheRootPageAndOpensOnTopOfItInOneBatch()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp();
        await app.StartAsync(host);
        var navigation = app.Services.GetRequiredService<INavigation>();
        await navigation.GoToAsync("/detail/1");
        await navigation.GoToAsync("/detail/2");
        var batchCount = host.Batches.Count;

        // Act
        await app.OpenRouteAsync("/detail/7");

        // Assert
        Stack(app).ShouldBe(["/", "/detail/7"]);
        host.Batches.Count.ShouldBe(batchCount + 1);
    }

    [Fact]
    public async Task RouteOfThePageOnTop_KeepsThePageAsItIs()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp();
        await app.StartAsync(host);
        await app.Services.GetRequiredService<INavigation>().GoToAsync("/detail/7");
        var page = host.LastTree.Descendants().Last(node => node.Type == "Page");

        // Act
        await app.OpenRouteAsync("/Detail/7/");

        // Assert
        host.LastTree.Descendants().Last(node => node.Type == "Page").ShouldBeSameAs(page);
        Stack(app).ShouldBe(["/", "/detail/7"]);
    }

    [Fact]
    public async Task RouteOfTheRootPage_GoesBackToIt()
    {
        // Arrange
        await using var app = CreateApp();
        await app.StartAsync(new RecordingHost());
        await app.Services.GetRequiredService<INavigation>().GoToAsync("/detail/7");

        // Act
        await app.OpenRouteAsync("/");

        // Assert
        Stack(app).ShouldBe(["/"]);
    }

    [Theory]
    [InlineData("/detail/7")]
    [InlineData("/detail/7?from=tile")]
    [InlineData("//detail/7")]
    [InlineData("https://example.com//detail/7")]
    [InlineData("myapp://detail/7")]
    [InlineData("myapp:///detail/7")]
    [InlineData("myapp:detail/7#top")]
    [InlineData("https://example.com/detail/7?x=1")]
    public async Task RouteOrLink_ToAPage_OpensIt(string routeOrLink)
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp();
        await app.StartAsync(host);

        // Act
        await app.OpenRouteAsync(routeOrLink);

        // Assert
        host.LastTree.Descendants().Last(node => node.Type == "Page").Single("Label").Content.ShouldBe("Detail 7");
    }

    [Theory]
    [InlineData("/nothing")]
    [InlineData("/detail/seven")]
    [InlineData("detail/7")]
    [InlineData("")]
    [InlineData("content://com.example/detail/7")]
    [InlineData("javascript:alert(1)")]
    public async Task RouteOrLink_ToNoPage_IsIgnoredAndLogged(string routeOrLink)
    {
        // Arrange
        var host = new RecordingHost();
        var log = new RecordingLoggerProvider();
        var handler = new RecordingLaunchRouteHandler();
        await using var app = CreateApp(services => services
            .AddSingleton<ILoggerProvider>(log)
            .AddSingleton<ILaunchRouteHandler>(handler));
        await app.StartAsync(host);

        // Act
        await app.OpenRouteAsync(routeOrLink);

        // Assert
        Stack(app).ShouldBe(["/"]);
        handler.Routes.ShouldBeEmpty();
        host.Errors.ShouldBeEmpty();
        log.Entries.ShouldContain(entry => entry.Message.Contains("none of its pages", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OwnHandler_GetsTheRouteInsteadOfTheDefault()
    {
        // Arrange
        var handler = new RecordingLaunchRouteHandler();
        await using var app = CreateApp(services => services.AddSingleton<ILaunchRouteHandler>(handler));
        await app.OpenRouteAsync("myapp://detail/7");
        var routesWithoutScreen = handler.Routes.Count;

        // Act
        await app.StartAsync(new RecordingHost());
        await app.OpenRouteAsync("/detail/8");

        // Assert
        routesWithoutScreen.ShouldBe(0);
        handler.Routes.ShouldBe(["/detail/7", "/detail/8"]);
        Stack(app).ShouldBe(["/"]);
    }

    [Fact]
    public async Task RouteWithoutAScreen_OpensOnTheNextOneOnce()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp();
        await app.StartAsync(host);
        await app.Services.GetRequiredService<INavigation>().GoToAsync("/detail/1");
        await app.DetachAsync(host);
        await app.OpenRouteAsync("/detail/7");

        // Act
        await app.StartAsync(host);
        var stack = Stack(app);
        await app.Services.GetRequiredService<INavigation>().GoBackAsync();
        await app.DetachAsync(host);
        await app.StartAsync(host);

        // Assert
        stack.ShouldBe(["/", "/detail/7"]);
        Stack(app).ShouldBe(["/"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RoutesRightAfterEachOther_OpenInTheirOrder(bool isStarted)
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var handler = new RecordingLaunchRouteHandler();
        using var isFirstOpening = new ManualResetEventSlim();
        using var isSecondAsked = new ManualResetEventSlim();
        var openings = 0;
        await using var app = CreateApp(services => services.AddTransient<ILaunchRouteHandler>(_ =>
        {
            if (Interlocked.Increment(ref openings) == 1)
            {
                isFirstOpening.Set();
                isSecondAsked.Wait(cancellationToken);
            }

            return handler;
        }));
        if (isStarted)
        {
            await app.StartAsync(new RecordingHost());
        }
        else
        {
            await app.OpenRouteAsync("/detail/7");
        }

        // Act
        var first = Task.Run(() => isStarted ? app.OpenRouteAsync("/detail/7") : app.StartAsync(new RecordingHost()), cancellationToken);
        isFirstOpening.Wait(cancellationToken);
        var second = app.OpenRouteAsync("/detail/8");
        isSecondAsked.Set();
        await Task.WhenAll(first, second);

        // Assert
        handler.Routes.ShouldBe(["/detail/7", "/detail/8"]);
    }

    private static IReadOnlyList<string> Stack(WatchiousApp app)
    {
        return app.Services.GetRequiredService<INavigation>().Stack;
    }

    private static WatchiousApp CreateApp(Action<IServiceCollection>? configureServices = null)
    {
        var builder = WatchiousApp.CreateBuilder()
            .UseWatchiousApp<NavigationRootPage>()
            .AddRoute<NavigationRootPage>("/")
            .AddRoute<DetailPage>("/detail/{Id:int}");
        configureServices?.Invoke(builder.Services);
        return builder.Build();
    }

    private sealed class RecordingLaunchRouteHandler : ILaunchRouteHandler
    {
        public List<string> Routes { get; } = [];

        public Task OpenAsync(string route)
        {
            Routes.Add(route);
            return Task.CompletedTask;
        }
    }
}
