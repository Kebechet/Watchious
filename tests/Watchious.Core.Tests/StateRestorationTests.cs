using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Navigation;
using Xunit;

namespace Watchious.Core.Tests;

// The watch ends the app in the background: the next process gets the open pages and what they keep.
public class StateRestorationTests
{
    [Fact]
    public async Task Restore_OpensTheSamePagesInTheFirstBatch()
    {
        // Arrange
        await using var ended = CreateApp();
        await ended.StartAsync(new RecordingHost());
        await GoToAsync(ended, "/detail/7");
        await GoToAsync(ended, "/kept/2");
        var host = new RecordingHost();
        await using var app = CreateApp();

        // Act
        app.RestoreState(ended.SaveState()!);
        await app.StartAsync(host);

        // Assert
        Stack(app).ShouldBe(["/", "/detail/7", "/kept/2"]);
        host.Batches.Count.ShouldBe(1);
        Labels(host).ShouldBe(["Count: 0", "Detail 7", "Kept 2: 0"]);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task Restore_GivesEachPageItsOwnValues()
    {
        // Arrange
        var endedHost = new RecordingHost();
        await using var ended = CreateApp();
        await ended.StartAsync(endedHost);
        await GoToAsync(ended, "/kept/1");
        await ClickAsync(ended, endedHost);
        await GoToAsync(ended, "/kept/2");
        await ClickAsync(ended, endedHost);
        await ClickAsync(ended, endedHost);
        var host = new RecordingHost();
        await using var app = CreateApp();

        // Act
        app.RestoreState(ended.SaveState()!);
        await app.StartAsync(host);

        // Assert
        Labels(host).ShouldBe(["Count: 0", "Kept 1: 1", "Kept 2: 2"]);
    }

    [Fact]
    public async Task Restore_PageThatBecameTheRoot_IsTheRootAgain()
    {
        // Arrange
        await using var ended = CreateApp();
        await ended.StartAsync(new RecordingHost());
        await GoToAsync(ended, "//kept/1");
        await GoToAsync(ended, "/detail/7");
        var host = new RecordingHost();
        await using var app = CreateApp();

        // Act
        app.RestoreState(ended.SaveState()!);
        await app.StartAsync(host);

        // Assert
        Stack(app).ShouldBe(["/kept/1", "/detail/7"]);
        Labels(host).ShouldBe(["Kept 1: 0", "Detail 7"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Save_StopsBelowAPageThatAnotherProcessCouldNotShow(bool hasParameters)
    {
        // Arrange
        await using var app = CreateApp();
        await app.StartAsync(new RecordingHost());
        await GoToAsync(app, "/kept/1");
        var navigation = app.Services.GetRequiredService<INavigation>();
        if (hasParameters)
        {
            await navigation.GoToAsync("/kept/2", new Dictionary<string, object?> { ["Id"] = 3 });
        }
        else
        {
            _ = navigation.GoToForResultAsync<string>("/kept/2");
        }

        await GoToAsync(app, "/detail/7");
        await using var restored = CreateApp();

        // Act
        restored.RestoreState(app.SaveState()!);

        // Assert
        Stack(restored).ShouldBe(["/", "/kept/1"]);
    }

    [Fact]
    public async Task ClosedPage_LosesItsValues()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp();
        await app.StartAsync(host);
        await GoToAsync(app, "/kept/1");
        await ClickAsync(app, host);

        // Act
        await app.Services.GetRequiredService<INavigation>().GoBackAsync();
        var state = app.SaveState();
        await GoToAsync(app, "/kept/1");

        // Assert
        state.ShouldBeNull();
        Labels(host).ShouldBe(["Count: 0", "Kept 1: 0"]);
    }

    [Fact]
    public async Task NewHostInTheSameProcess_KeepsTheValues()
    {
        // Arrange
        var firstHost = new RecordingHost();
        var secondHost = new RecordingHost();
        await using var app = CreateApp();
        await app.StartAsync(firstHost);
        await GoToAsync(app, "/kept/1");
        await ClickAsync(app, firstHost);
        await app.DetachAsync(firstHost);

        // Act
        await app.StartAsync(secondHost);

        // Assert
        Labels(secondHost).ShouldBe(["Count: 0", "Kept 1: 1"]);
    }

    [Theory]
    [InlineData("""{"pages":[{"route":"/"},{"route":"/gone"},{"route":"/detail/3"}]}""", "/|/detail/3")]
    [InlineData("""{"pages":[]}""", "/")]
    [InlineData("""{"pages":null}""", "/")]
    [InlineData("null", "/")]
    [InlineData("not json", "/")]
    public async Task Restore_LeavesOutWhatItCannotRead(string state, string expected)
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp();

        // Act
        app.RestoreState(state);
        await app.StartAsync(host);

        // Assert
        Stack(app).ShouldBe(expected.Split('|'));
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task Restore_InAnAppThatIsOnTheScreen_ChangesNothing()
    {
        // Arrange
        await using var app = CreateApp();
        await app.StartAsync(new RecordingHost());

        // Act
        app.RestoreState("""{"pages":[{"route":"/"},{"route":"/detail/3"}]}""");

        // Assert
        Stack(app).ShouldBe(["/"]);
    }

    [Fact]
    public async Task RouteTheAppIsOpenedWith_ReplacesTheRestoredPages()
    {
        // Arrange
        await using var app = CreateApp();
        app.RestoreState("""{"pages":[{"route":"/"},{"route":"/detail/3"}]}""");

        // Act
        await app.OpenRouteAsync("/detail/7");
        await app.StartAsync(new RecordingHost());

        // Assert
        Stack(app).ShouldBe(["/", "/detail/7"]);
    }

    private static WatchiousApp CreateApp()
    {
        return WatchiousApp.CreateBuilder()
            .UseWatchiousApp<NavigationRootPage>()
            .AddRoute<DetailPage>("/detail/{Id:int}")
            .AddRoute<KeptCountPage>("/kept/{Id:int}")
            .Build();
    }

    private static Task GoToAsync(WatchiousApp app, string route)
    {
        return app.Services.GetRequiredService<INavigation>().GoToAsync(route);
    }

    private static IReadOnlyList<string> Stack(WatchiousApp app)
    {
        return app.Services.GetRequiredService<INavigation>().Stack;
    }

    private static IEnumerable<string?> Labels(RecordingHost host)
    {
        return host.LastTree.Descendants().Where(node => node.Type == "Label").Select(node => node.Content);
    }

    private static Task ClickAsync(WatchiousApp app, RecordingHost host)
    {
        var button = host.LastTree.Descendants().Last(node => node.Type == "Button" && node.Attribute("Text") == "Keep +1");
        return app.DispatchEventAsync(button.Events["click"], "click", null);
    }
}
