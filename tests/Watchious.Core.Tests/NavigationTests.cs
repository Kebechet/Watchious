using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Navigation;
using Xunit;

namespace Watchious.Core.Tests;

public class NavigationTests
{
    [Fact]
    public async Task Start_ShowsTheRootPageInANavigationStack()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;

        // Act
        var stack = host.LastTree.VisibleChildren.ShouldHaveSingleItem();

        // Assert
        stack.Type.ShouldBe("NavigationStack");
        var page = stack.VisibleChildren.ShouldHaveSingleItem();
        page.Type.ShouldBe("Page");
        page.Attribute("Route").ShouldBe("/");
        app.Services.GetRequiredService<INavigation>().Stack.ShouldBe(["/"]);
    }

    [Fact]
    public async Task GoTo_PushesThePageWithItsRouteParameters()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;

        // Act
        await ClickAsync(app, host, "Open");

        // Assert
        var pages = Pages(host);
        pages.Select(page => page.Attribute("Route")).ShouldBe(["/", "/detail/7"]);
        pages[1].Single("Label").Content.ShouldBe("Detail 7");
        var navigation = app.Services.GetRequiredService<INavigation>();
        navigation.Stack.ShouldBe(["/", "/detail/7"]);
        navigation.CanGoBack.ShouldBeTrue();
    }

    [Fact]
    public async Task GoBack_ShowsThePreviousPageWithItsState()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        await ClickAsync(app, host, "+1");
        await ClickAsync(app, host, "+1");
        var rootPage = Pages(host)[0];
        var rootNodeIds = rootPage.Descendants().Select(node => node.Id).ToList();
        await ClickAsync(app, host, "Open");

        // Act
        await app.Services.GetRequiredService<INavigation>().GoBackAsync();

        // Assert
        Pages(host).ShouldHaveSingleItem().ShouldBeSameAs(rootPage);
        rootPage.Single("Label").Content.ShouldBe("Count: 2");
        rootPage.Descendants().Select(node => node.Id).ShouldBe(rootNodeIds);
    }

    [Fact]
    public async Task NativeBack_PopsToThePageCountTheHostReports()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var navigation = app.Services.GetRequiredService<INavigation>();
        await navigation.GoToAsync("/detail/1");
        await navigation.GoToAsync("/detail/2");
        var backHandlerId = host.LastTree.Single("NavigationStack").Events["back"];

        // Act
        await app.DispatchEventAsync(backHandlerId, "back", "1");

        // Assert
        Pages(host).Select(page => page.Attribute("Route")).ShouldBe(["/"]);
        navigation.Stack.ShouldBe(["/"]);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task GoBackToRoot_LeavesOnlyTheRootPage()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var navigation = app.Services.GetRequiredService<INavigation>();
        await navigation.GoToAsync("/detail/1");
        await navigation.GoToAsync("/detail/2");

        // Act
        await navigation.GoBackToRootAsync();

        // Assert
        Pages(host).Select(page => page.Attribute("Route")).ShouldBe(["/"]);
        navigation.CanGoBack.ShouldBeFalse();
    }

    [Fact]
    public async Task GoBack_OnTheRootPage_DoesNothing()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;

        // Act
        await app.Services.GetRequiredService<INavigation>().GoBackAsync();

        // Assert
        Pages(host).ShouldHaveSingleItem();
        host.Batches.Count.ShouldBe(1);
    }

    [Fact]
    public async Task GoTo_UnknownRoute_Throws()
    {
        // Arrange
        var (app, _) = await StartAsync();
        await using var disposeApp = app;
        var navigation = app.Services.GetRequiredService<INavigation>();

        // Act
        var goToUnknown = () => navigation.GoToAsync("/nowhere");

        // Assert
        await goToUnknown.ShouldThrowAsync<ArgumentException>();
        navigation.Stack.ShouldBe(["/"]);
    }

    [Fact]
    public async Task Dispose_UnsubscribesTheRootFromNavigationChanges()
    {
        // Arrange
        var (app, host) = await StartAsync();
        var navigation = (NavigationService)app.Services.GetRequiredService<INavigation>();
        navigation.HasChangedSubscribers.ShouldBeTrue();

        // Act
        await app.DisposeAsync();
        await navigation.GoToAsync("/detail/3");

        // Assert
        navigation.HasChangedSubscribers.ShouldBeFalse();
        host.Batches.Count.ShouldBe(1);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task DoubleTap_OnAButtonThatOpensAPage_OpensItOnce()
    {
        // Arrange: both taps come from the button the host showed before the page opened.
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var openHandlerId = Button(host, "Open").Events["click"];

        // Act
        await app.DispatchEventAsync(openHandlerId, "click", null);
        await app.DispatchEventAsync(openHandlerId, "click", null);

        // Assert
        app.Services.GetRequiredService<INavigation>().Stack.ShouldBe(["/", "/detail/7"]);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task Tap_OnAPageThatAnotherCovers_IsIgnored()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var addHandlerId = Button(host, "+1").Events["click"];
        await ClickAsync(app, host, "Open");

        // Act
        await app.DispatchEventAsync(addHandlerId, "click", null);
        await app.Services.GetRequiredService<INavigation>().GoBackAsync();

        // Assert
        Pages(host).ShouldHaveSingleItem().Single("Label").Content.ShouldBe("Count: 0");
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task Tap_OnThePageBackOnTop_Works()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        await ClickAsync(app, host, "Open");
        await app.Services.GetRequiredService<INavigation>().GoBackAsync();

        // Act
        await ClickAsync(app, host, "+1");
        await ClickAsync(app, host, "Open");

        // Assert
        Pages(host)[0].Single("Label").Content.ShouldBe("Count: 1");
        app.Services.GetRequiredService<INavigation>().Stack.ShouldBe(["/", "/detail/7"]);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task GoTo_WithParameters_HandsTheObjectsToThePage()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var goal = new ParametersPage.NamedGoal("Steps");
        var parameters = new Dictionary<string, object?> { ["Goal"] = goal, ["distance"] = 5.5 };

        // Act
        await Navigation(app).GoToAsync("/parameters/3", parameters);
        parameters["Goal"] = null;

        // Assert
        Shown(host).ShouldBe("3||False||5.5|Steps");
        Navigation(app).Stack.ShouldBe(["/", "/parameters/3"]);
        host.Errors.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/parameters/3?name=a%20b+c&isNew=true&Day=2026-12-25&distance=5.5", "3|a b c|True|2026-12-25|5.5|")]
    [InlineData("/parameters/3?id=4", "3||False||0|")]
    [InlineData("/parameters?id=4&id=5&unknown=x&secret=y#end", "4||False||0|")]
    [InlineData("/parameters?day=&name=", "0||False||0|")]
    [InlineData("/parameters?name=1%2B1%26x%3D2", "0|1+1&x=2|False||0|")]
    public async Task GoTo_WithAQueryString_FillsTheParametersOfTheSameNames(string route, string shown)
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;

        // Act
        await Navigation(app).GoToAsync(route);

        // Assert
        Shown(host).ShouldBe(shown);
        Navigation(app).Stack.ShouldBe(["/", route]);
        host.Errors.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/parameters?id=four", "\"four\" for ParametersPage.Id")]
    [InlineData("/parameters?goal=Steps", "\"Steps\" for ParametersPage.Goal")]
    [InlineData("/parameters?filter=x", "ParametersPage.BrowserFilter has [SupplyParameterFromQuery]")]
    public async Task GoTo_WithAQueryStringThatDoesNotFit_SaysSo(string route, string problem)
    {
        // Arrange
        var (app, _) = await StartAsync();
        await using var disposeApp = app;

        // Act
        var goTo = () => Navigation(app).GoToAsync(route);

        // Assert
        var exception = await goTo.ShouldThrowAsync<ArgumentException>();
        exception.Message.ShouldContain(problem);
        Navigation(app).Stack.ShouldBe(["/"]);
    }

    [Theory]
    [InlineData("//parameters/3", "/parameters/3")]
    [InlineData("///parameters/3", "/parameters/3")]
    [InlineData("../parameters/3", "/|/detail/1|/parameters/3")]
    [InlineData("../../parameters/3", "/|/parameters/3")]
    [InlineData("../../../../parameters/3", "/parameters/3")]
    [InlineData("..", "/|/detail/1")]
    [InlineData("../..", "/")]
    [InlineData("../../../..", "/")]
    [InlineData("//", "/")]
    public async Task GoTo_AbsoluteOrRelativeRoute_ReplacesOrClosesPages(string route, string stack)
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        await Navigation(app).GoToAsync("/detail/1");
        await Navigation(app).GoToAsync("/detail/2");
        var batchCount = host.Batches.Count;

        // Act
        await Navigation(app).GoToAsync(route);

        // Assert
        Navigation(app).Stack.ShouldBe(stack.Split('|'));
        Pages(host).Select(page => page.Attribute("Route")).ShouldBe(stack.Split('|'));
        host.Batches.Count.ShouldBe(batchCount + 1);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task GoTo_AbsoluteRouteOfTheRootPage_KeepsItsState()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        await ClickAsync(app, host, "+1");
        await ClickAsync(app, host, "Open");

        // Act
        await Navigation(app).GoToAsync("//");

        // Assert
        Pages(host).ShouldHaveSingleItem().Single("Label").Content.ShouldBe("Count: 1");
    }

    [Fact]
    public async Task GoTo_RelativeRouteOnTheRootPage_ReplacesIt()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;

        // Act
        await Navigation(app).GoToAsync("..");
        await Navigation(app).GoToAsync("../detail/1");

        // Assert
        Pages(host).Select(page => page.Attribute("Route")).ShouldBe(["/detail/1"]);
        Navigation(app).CanGoBack.ShouldBeFalse();
    }

    [Theory]
    [InlineData("//nowhere")]
    [InlineData("../nowhere")]
    [InlineData("..?id=5")]
    public async Task GoTo_AbsoluteOrRelativeRouteOfNoPage_Throws(string route)
    {
        // Arrange
        var (app, _) = await StartAsync();
        await using var disposeApp = app;
        await Navigation(app).GoToAsync("/detail/1");

        // Act
        var goTo = () => Navigation(app).GoToAsync(route);

        // Assert
        await goTo.ShouldThrowAsync<ArgumentException>();
        Navigation(app).Stack.ShouldBe(["/", "/detail/1"]);
    }

    [Fact]
    public async Task GoToForResult_ReturnsWhatThePagePassedBack()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var goal = new ParametersPage.NamedGoal("Steps");

        // Act
        var result = Navigation(app).GoToForResultAsync<ParametersPage.NamedGoal>("/parameters", new Dictionary<string, object?> { ["Goal"] = goal });
        var isWaiting = !result.IsCompleted;
        await ClickAsync(app, host, "Choose");

        // Assert
        isWaiting.ShouldBeTrue();
        (await result).ShouldBeSameAs(goal);
        Navigation(app).Stack.ShouldBe(["/"]);
    }

    [Theory]
    [InlineData("native")]
    [InlineData("back")]
    [InlineData("root")]
    [InlineData("//detail/1")]
    [InlineData("../detail/1")]
    public async Task GoToForResult_PageThatClosesWithoutAResult_ReturnsTheDefault(string way)
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var result = Navigation(app).GoToForResultAsync<int?>("/parameters");

        // Act
        await (way switch
        {
            "native" => app.DispatchEventAsync(host.LastTree.Single("NavigationStack").Events["back"], "back", "1"),
            "back" => ClickAsync(app, host, "Back"),
            "root" => Navigation(app).GoBackToRootAsync(),
            _ => Navigation(app).GoToAsync(way),
        });

        // Assert
        (await result.WaitAsync(TestContext.Current.CancellationToken)).ShouldBeNull();
    }

    [Fact]
    public async Task GoToForResult_PageBelowOthers_WaitsUntilItCloses()
    {
        // Arrange
        var (app, _) = await StartAsync();
        await using var disposeApp = app;
        var result = Navigation(app).GoToForResultAsync<string>("/parameters");
        await Navigation(app).GoToAsync("/detail/1");

        // Act: this is the result of another page.
        await Navigation(app).GoBackWithResultAsync("detail");
        var isWaiting = !result.IsCompleted;
        await Navigation(app).GoBackWithResultAsync("parameters");

        // Assert
        isWaiting.ShouldBeTrue();
        (await result).ShouldBe("parameters");
    }

    [Fact]
    public async Task GoToForResult_ResultOfAnotherType_Throws()
    {
        // Arrange
        var (app, _) = await StartAsync();
        await using var disposeApp = app;
        var result = Navigation(app).GoToForResultAsync<string>("/parameters");

        // Act
        await Navigation(app).GoBackWithResultAsync(5);

        // Assert
        var exception = await Should.ThrowAsync<InvalidCastException>(result);
        exception.Message.ShouldContain("System.Int32 instead of a System.String");
    }

    [Theory]
    [InlineData("//parameters")]
    [InlineData("../parameters")]
    [InlineData("..")]
    public async Task GoToForResult_RouteThatClosesTheWaitingPage_Throws(string route)
    {
        // Arrange
        var (app, _) = await StartAsync();
        await using var disposeApp = app;

        // Act
        var goTo = () => Navigation(app).GoToForResultAsync<string>(route);

        // Assert
        await goTo.ShouldThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Navigating_NamesBothPagesBeforeTheyChange()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var raised = new List<string>();
        Navigation(app).Navigating += (_, args) => raised.Add($"{args.CurrentRoute} > {args.TargetRoute} at {Navigation(app).Stack[^1]}");

        // Act
        await Navigation(app).GoToAsync("/detail/1");
        await Navigation(app).GoToAsync("../detail/2");
        await Navigation(app).GoBackAsync();
        await Navigation(app).GoBackAsync();
        await Navigation(app).GoToAsync("/detail/3");
        await app.DispatchEventAsync(host.LastTree.Single("NavigationStack").Events["back"], "back", "1");

        // Assert: not for going back from the root page, which changes nothing.
        raised.ShouldBe(
        [
            "/ > /detail/1 at /",
            "/detail/1 > /detail/2 at /detail/1",
            "/detail/2 > / at /detail/2",
            "/ > /detail/3 at /",
            "/detail/3 > / at /detail/3",
        ]);
    }

    [Fact]
    public async Task Navigating_Cancelled_LeavesTheStackAsItIs()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        await Navigation(app).GoToAsync("/detail/1");
        var batchCount = host.Batches.Count;
        var navigatedCount = 0;
        Navigation(app).Navigating += (_, args) => args.Cancel();
        Navigation(app).Navigated += (_, _) => navigatedCount++;

        // Act
        await Navigation(app).GoToAsync("/detail/2");
        await Navigation(app).GoBackAsync();
        await Navigation(app).GoToAsync("//parameters");
        var result = await Navigation(app).GoToForResultAsync<string>("/parameters");

        // Assert
        result.ShouldBeNull();
        Navigation(app).Stack.ShouldBe(["/", "/detail/1"]);
        host.Batches.Count.ShouldBe(batchCount);
        navigatedCount.ShouldBe(0);
    }

    [Fact]
    public async Task Navigating_HandlerThatOpensAnotherPageInstead_Works()
    {
        // Arrange: such as a sign-in.
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        Navigation(app).Navigating += (_, args) =>
        {
            if (args.TargetRoute == "/detail/7")
            {
                args.Cancel();
                _ = Navigation(app).GoToAsync("/parameters");
            }
        };

        // Act
        await ClickAsync(app, host, "Open");

        // Assert
        Navigation(app).Stack.ShouldBe(["/", "/parameters"]);
        host.Errors.ShouldBeEmpty();
    }

    private static INavigation Navigation(WatchiousApp app)
    {
        return app.Services.GetRequiredService<INavigation>();
    }

    private static string? Shown(RecordingHost host)
    {
        return Pages(host)[^1].Single("Label").Content;
    }

    private static async Task<(WatchiousApp App, RecordingHost Host)> StartAsync()
    {
        var host = new RecordingHost();
        var app = WatchiousApp.CreateBuilder()
            .UseWatchiousApp<NavigationRootPage>()
            .AddRoute<NavigationRootPage>("/")
            .AddRoute<DetailPage>("/detail/{Id:int}")
            .AddRoute<ParametersPage>("/parameters/{Id:int?}")
            .Build();
        await app.StartAsync(host);
        host.Errors.ShouldBeEmpty();
        return (app, host);
    }

    private static Task ClickAsync(WatchiousApp app, RecordingHost host, string buttonText)
    {
        return app.DispatchEventAsync(Button(host, buttonText).Events["click"], "click", null);
    }

    private static UiNode Button(RecordingHost host, string text)
    {
        return host.LastTree.Descendants().Last(node => node.Type == "Button" && node.Content == text);
    }

    private static List<UiNode> Pages(RecordingHost host)
    {
        return [.. host.LastTree.Single("NavigationStack").VisibleChildren];
    }
}
