using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Navigation;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

public class ScrollTests
{
    [Fact]
    public async Task ScrollTo_IsSentUntilTheWatchAnswers()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = await StartAsync(host);
        var page = ScrollPage.Current!;

        // Act
        var scrolling = await page.RunAsync(page => page.List.ScrollToAsync(12, ScrollToPosition.Center));

        // Assert
        var list = host.LastTree.Single("List");
        list.Attributes["ScrollTo"].ShouldBe("1 true Row 12 Center");
        scrolling.IsCompleted.ShouldBeFalse();

        await app.DispatchEventAsync(list.Events["scrolledto"], "scrolledto", "1");
        await scrolling.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        host.LastTree.Single("List").Attributes.ShouldNotContainKey("ScrollTo");
        host.LastTree.Single("List").Events.ShouldNotContainKey("scrolledto");
    }

    [Fact]
    public async Task ScrollToStartAndEnd_AreSent()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = await StartAsync(host);
        var page = ScrollPage.Current!;

        // Act
        var first = await page.RunAsync(page => page.List.ScrollToEndAsync());
        var second = await page.RunAsync(page => page.List.ScrollToStartAsync(isAnimated: false));

        // Assert
        await first.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        second.IsCompleted.ShouldBeFalse();
        host.LastTree.Single("List").Attributes["ScrollTo"].ShouldBe("2 false Start");
    }

    [Fact]
    public async Task AnswerToAnOlderRequest_DoesNotEndTheNewOne()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = await StartAsync(host);
        var page = ScrollPage.Current!;
        await page.RunAsync(page => page.List.ScrollToEndAsync());
        var second = await page.RunAsync(page => page.List.ScrollToStartAsync());

        // Act
        await app.DispatchEventAsync(host.LastTree.Single("List").Events["scrolledto"], "scrolledto", "1");

        // Assert
        second.IsCompleted.ShouldBeFalse();
        host.LastTree.Single("List").Attributes["ScrollTo"].ShouldBe("2 true Start");
    }

    [Fact]
    public async Task ScrollIntoView_IsSentWithTheControl()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = await StartAsync(host);
        var page = ScrollPage.Current!;

        // Act
        var scrolling = await page.RunAsync(page => page.Label.ScrollIntoViewAsync(ScrollToPosition.End, isAnimated: false));

        // Assert
        var label = host.LastTree.Single("Label");
        label.Attributes["ScrollIntoView"].ShouldBe("1 false End");
        await app.DispatchEventAsync(label.Events["scrolledintoview"], "scrolledintoview", "1");
        await scrolling.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        host.LastTree.Single("Label").Attributes.ShouldNotContainKey("ScrollIntoView");
    }

    // The app would wait for it forever otherwise: the watch answers once.
    [Fact]
    public async Task Answer_WhileAnotherPageIsOnTop_Counts()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = await StartAsync(host);
        var page = ScrollPage.Current!;
        var scrolling = await page.RunAsync(page => page.List.ScrollToEndAsync());
        var answer = host.LastTree.Single("List").Events["scrolledto"];
        await page.RunAsync(page => page.OpenAnotherPageAsync());

        // Act
        await app.DispatchEventAsync(answer, "scrolledto", "1");

        // Assert
        await scrolling.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ControlThatIsGone_CancelsWhatWaitsForIt()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = await StartAsync(host);
        var page = ScrollPage.Current!;
        var list = page.List;
        var label = page.Label;
        var requests = new[]
        {
            await page.RunAsync(page => page.List.ScrollToEndAsync()),
            await page.RunAsync(page => page.Label.ScrollIntoViewAsync()),
            await page.RunAsync(page => page.Messages.ScrollToAsync("Message 3")),
        };

        // Act
        await page.RunAsync(page =>
        {
            page.Hide();
            return Task.CompletedTask;
        });

        // Assert
        requests.ShouldAllBe(request => request.IsCanceled);
        list.ScrollToStartAsync().IsCanceled.ShouldBeTrue();
        label.ScrollIntoViewAsync().IsCanceled.ShouldBeTrue();
    }

    [Fact]
    public async Task ScrollToAnItem_IsSentWithItsId()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = await StartAsync(host);
        var page = ScrollPage.Current!;

        // Act
        await page.RunAsync(page =>
        {
            // Without a render in between.
            page.Items.Insert(0, "Older");
            return page.Messages.ScrollToAsync("Message 40", ScrollToPosition.Start);
        });

        // Assert
        var virtualize = host.LastTree.Single("Virtualize");
        virtualize.Attributes["ItemIds"].ShouldBe("51,1-50");
        virtualize.Attributes["ScrollTo"].ShouldBe("1 true Item 40 Start");
    }

    [Fact]
    public async Task ScrollToAnItemThatIsNotThere_Throws()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = await StartAsync(host);
        var page = ScrollPage.Current!;

        // Act
        var scroll = () => page.RunAsync(page => page.Messages.ScrollToAsync("Message 99"));

        // Assert
        await scroll.ShouldThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task ScrollToANegativeRow_Throws()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = await StartAsync(host);

        // Act
        var scroll = () => ScrollPage.Current!.RunAsync(page => page.List.ScrollToAsync(-1));

        // Assert
        await scroll.ShouldThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task ListThatStartsAtItsEnd_RendersTheLastItemsFirst()
    {
        // Arrange
        var host = new RecordingHost();

        // Act
        await using var app = await StartAsync(host, startsAtEnd: true);

        // Assert
        host.LastTree.Single("List").Attributes["StartsAtEnd"].ShouldBe("true");
        RenderedItems(host).ShouldBe((40, 50));
    }

    [Fact]
    public async Task ListAtItsEnd_RendersANewItemAtOnce()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = await StartAsync(host, startsAtEnd: true);
        await TellShownRowsAsync(app, host, "46 49");

        // Act
        await ScrollPage.Current!.RunAsync(page => page.Add(20));

        // Assert
        RenderedItems(host).Last.ShouldBe(70);
    }

    [Fact]
    public async Task ListThatTheUserHasScrolledAway_KeepsItsRows()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = await StartAsync(host, startsAtEnd: true);
        await TellShownRowsAsync(app, host, "0 3");
        var before = RenderedItems(host);

        // Act: older ones on top, as when the user reads back.
        await ScrollPage.Current!.RunAsync(page => page.InsertOlder(30));

        // Assert: the last ones of the older messages are ready above them.
        RenderedItems(host).ShouldBe((71, before.Last));
    }

    [Fact]
    public async Task TestWatch_AnswersByItself()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(() => WatchiousApp.CreateBuilder().UseWatchiousApp<ScrollPage>().Build());

        // Act
        await watch.Find<Button>("Last").TapAsync();

        // Assert
        watch.Find<Label>("Arrived");
        watch.Find<Card>("Message 50");
        watch.FindAll<Card>("Message 1").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Item", "Message 30")]
    [InlineData("Row", "Message 20")]
    public async Task TestWatch_HasTheRowThatThePageScrollsTo(string button, string message)
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(() => WatchiousApp.CreateBuilder().UseWatchiousApp<ScrollPage>().Build());

        // Act
        await watch.Find<Button>(button).TapAsync();

        // Assert
        await watch.WaitForAsync<Label>("Arrived", cancellationToken: TestContext.Current.CancellationToken);
        watch.Find<Card>(message);
    }

    [Fact]
    public async Task HorizontalScrollView_HasTheSameProperties()
    {
        // Act
        var node = await SingleControl.RenderAsync(typeof(ScrollView), new Dictionary<string, object?>
        {
            [nameof(ScrollView.Orientation)] = ScrollOrientation.Horizontal,
            [nameof(ScrollView.Padding)] = new Thickness(12, 4),
            [nameof(ScrollView.StartsAtEnd)] = true,
        });

        // Assert
        node.Type.ShouldBe("HorizontalScrollView");
        node.Attribute("Padding").ShouldBe("12 4 12 4");
        node.Attribute("StartsAtEnd").ShouldBe("true");
        node.Attributes.ShouldNotContainKey("Orientation");
    }

    [Fact]
    public async Task ChoiceInAHorizontalScrollView_IsScrolledTo()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = SampleApp.Create();
        await app.StartAsync(host);
        await app.Services.GetRequiredService<INavigation>().GoToAsync("/shopping");

        // Act
        var choosing = app.DispatchEventAsync(host.Button("Fruit").Events["click"], "click", null);

        // Assert
        var fruit = host.Button("Fruit");
        fruit.Attributes["ScrollIntoView"].ShouldBe("1 true Center");
        host.LastTree.Single("Card").Attributes["Title"].ShouldBe("Apples");
        await app.DispatchEventAsync(fruit.Events["scrolledintoview"], "scrolledintoview", "1");
        await choosing.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task TestWatch_NeedsNoSwipeInAHorizontalScrollView()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/shopping" });
        var aisles = watch.Find<ScrollView>();

        // Act
        await aisles.Find<Button>("Frozen").TapAsync();

        // Assert
        watch.FindAll<Card>().ShouldBeEmpty();
        var error = await Should.ThrowAsync<InvalidOperationException>(() => aisles.Find<Button>("Frozen").SwipeAsync(SwipeDirection.Left));
        error.Message.ShouldStartWith("A swipe Left only scrolls the ScrollView.");
    }

    private static async Task<WatchiousApp> StartAsync(RecordingHost host, bool startsAtEnd = false)
    {
        ScrollPage.StartsAtEnd = startsAtEnd;
        var app = WatchiousApp.CreateBuilder().UseWatchiousApp<ScrollPage>().AddRoute<StaticPage>("/static").Build();
        await app.StartAsync(host);
        return app;
    }

    // The numbers of the first and the last message that have a row.
    private static (int First, int Last) RenderedItems(RecordingHost host)
    {
        var ids = host.LastTree.Single("Virtualize").Children.Select(item => int.Parse(item.Attributes["ItemId"]!)).ToList();
        return (ids[0], ids[^1]);
    }

    private static Task TellShownRowsAsync(WatchiousApp app, RecordingHost host, string range)
    {
        return app.DispatchEventAsync(host.LastTree.Single("Virtualize").Events["range"], "range", range);
    }
}
