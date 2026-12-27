using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// SwipeView and SwipeItem (https://github.com/Kebechet/Watchious/issues/129).
public class SwipeViewTests
{
    [Fact]
    public async Task Item_HasTheTrashCanOfADeletionUnlessItHasAnIcon()
    {
        // Act
        var delete = await SingleControl.RenderAsync(typeof(SwipeItem), new() { ["Text"] = "Delete", ["IsDestructive"] = true });
        var leave = await SingleControl.RenderAsync(typeof(SwipeItem), new() { ["Text"] = "Leave", ["IsDestructive"] = true, ["Icon"] = Icon.Close });
        var later = await SingleControl.RenderAsync(typeof(SwipeItem), new() { ["Text"] = "Later" });

        // Assert
        delete.Attributes.GetValueOrDefault("Icon").ShouldBe("Delete");
        leave.Attributes.GetValueOrDefault("Icon").ShouldBe("Close");
        later.Attributes.GetValueOrDefault("Icon").ShouldBeNull();
        later.Attributes.GetValueOrDefault("IsDestructive").ShouldBeNull();
    }

    [Fact]
    public async Task ItemsText_CanBeReadOnItsBackgroundColor()
    {
        // Act
        var dark = await SingleControl.RenderAsync(typeof(SwipeItem), new() { ["Text"] = "Done", ["BackgroundColor"] = Colors.DarkGreen });
        var light = await SingleControl.RenderAsync(typeof(SwipeItem), new() { ["Text"] = "Done", ["BackgroundColor"] = Colors.Yellow });
        var plain = await SingleControl.RenderAsync(typeof(SwipeItem), new() { ["Text"] = "Done" });

        // Assert
        dark.Attribute("TextColor").ShouldBe("#FFFFFFFF");
        light.Attribute("TextColor").ShouldBe("#000000FF");
        plain.Attributes.GetValueOrDefault("TextColor").ShouldBeNull();
        plain.Attributes.GetValueOrDefault("Background").ShouldBeNull();
    }

    [Fact]
    public async Task InvokeSwipeItem_RunsTheActionOfTheControlsRow()
    {
        // Arrange
        await using var watch = await StartAsync();

        // Act
        await watch.Find<Label>("Bread").InvokeSwipeItemAsync("Delete");
        await watch.Find<Button>("Milk").InvokeSwipeItemAsync("Done");

        // Assert
        watch.FindAll<Label>("Bread").ShouldBeEmpty();
        watch.Find<Button>("Milk (done)").IsShown.ShouldBeTrue();
        watch.FindAll<SwipeItem>("Delete").Count.ShouldBe(3);
    }

    [Fact]
    public async Task InvokeSwipeItem_WorksInARowOfAVirtualize()
    {
        // Arrange
        await using var watch = await StartAsync();

        // Act
        await watch.Find<Label>("Walk 2").InvokeSwipeItemAsync("Delete");

        // Assert
        watch.FindAll<Label>("Walk 2").ShouldBeEmpty();
        watch.Find<Label>("Walk 1").IsShown.ShouldBeTrue();
    }

    [Fact]
    public async Task InvokeSwipeItem_FailsWhereASwipeShowsNoActions()
    {
        // Arrange
        await using var watch = await StartAsync();

        // Act
        var unknown = () => watch.Find<Button>("Milk").InvokeSwipeItemAsync("Rename");
        var outsideAList = () => watch.Find<Label>("Outside").InvokeSwipeItemAsync("Delete");
        var withoutSwipeView = () => watch.Find<Label>("Plain row").InvokeSwipeItemAsync("Delete");
        var placeholder = () => watch.Find<Label>("Loading").InvokeSwipeItemAsync("Delete");

        // Assert
        (await unknown.ShouldThrowAsync<ControlNotFoundException>()).Message.ShouldContain("Rename");
        (await outsideAList.ShouldThrowAsync<InvalidOperationException>()).Message.ShouldContain("in no List");
        (await withoutSwipeView.ShouldThrowAsync<InvalidOperationException>()).Message.ShouldContain("in no SwipeView");
        (await placeholder.ShouldThrowAsync<InvalidOperationException>()).Message.ShouldContain("placeholder");
    }

    [Fact]
    public async Task Describe_ShowsTheActionsOfARow()
    {
        // Arrange
        await using var watch = await StartAsync();

        // Act
        var text = watch.Describe().ReplaceLineEndings("\n");

        // Assert
        text.ShouldContain("""
              SwipeView
                SwipeItem "Delete"
                SwipeItem "Done"
                Button "Milk"
            """.ReplaceLineEndings("\n"));
    }

    // Wear OS goes back on a swipe to the right, and has place for two.
    [Theory]
    [InlineData("wearos", 1, "Delete, Later / ")]
    [InlineData("wearos", 2, "Delete, Not done / ")]
    [InlineData("watchos", 1, "Delete, Later / Done")]
    [InlineData("watchos", 2, "Delete / Not done")]
    public void Preview_HasTheActionsWhereTheWatchHasThem(string platform, int steps, string expected)
    {
        // Arrange
        using var page = PreviewPage.OpenGolden(platform, "swipe-actions", steps);

        // Act
        var actions = page.Evaluate("""
            [...nodes.values()].filter((node) => node.type === 'SwipeView' && node.children.some((child) => child.type === 'Button'))
                .map((node) => [node.element.itemsAtEnd, node.element.itemsAtStart].map((items) => items.map((item) => attribute(item, 'Text')).join(', ')).join(' / '))
                .join(' | ')
            """);

        // Assert
        actions.ShouldBe(expected);
    }

    private static Task<TestWatch> StartAsync()
    {
        return TestWatch.StartAsync(() => WatchiousApp.CreateBuilder().UseWatchiousApp<SwipePage>().Build());
    }
}
