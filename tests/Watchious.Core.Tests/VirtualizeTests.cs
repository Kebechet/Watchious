using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

public class VirtualizeTests
{
    [Fact]
    public async Task LongList_SendsAnIdForEachItemAndOnlyTheFirstRows()
    {
        // Act
        var (app, host, _) = await StartAsync(1000);
        await using var disposeApp = app;

        // Assert
        Virtualize(host).Attribute("ItemIds").ShouldBe("1-1000");
        Rows(host).ShouldBe(Names(1, 10));
        Virtualize(host).Children.Select(row => row.Attribute("ItemId")).ShouldBe(Enumerable.Range(1, 10).Select(id => $"{id}"));
    }

    [Theory]
    [InlineData("100 105", 91, 116)]
    [InlineData("3 8", 1, 19)]
    [InlineData("990 999", 981, 1000)]
    public async Task ShownRows_AreSentWithTheOnesAroundThem(string range, int first, int last)
    {
        // Arrange
        var (app, host, _) = await StartAsync(1000);
        await using var disposeApp = app;

        // Act
        await ShowAsync(app, host, range);

        // Assert
        Rows(host).ShouldBe(Names(first, last));
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task ScrollingByAFewRows_SendsNothing()
    {
        // Arrange
        var (app, host, _) = await StartAsync(1000);
        await using var disposeApp = app;
        await ShowAsync(app, host, "100 105");
        var batchCount = host.Batches.Count;

        // Act
        await ShowAsync(app, host, "105 110");
        await ShowAsync(app, host, "96 101");

        // Assert
        host.Batches.Count.ShouldBe(batchCount);
    }

    [Fact]
    public async Task ScrollingOn_KeepsTheRowsThatAreStillClose()
    {
        // Arrange
        var (app, host, _) = await StartAsync(1000);
        await using var disposeApp = app;
        await ShowAsync(app, host, "100 105");
        var row = Row(host, "Walk 110");

        // Act
        await ShowAsync(app, host, "112 117");

        // Assert
        Rows(host).ShouldBe(Names(103, 128));
        Row(host, "Walk 110").ShouldBeSameAs(row);
    }

    [Theory]
    [InlineData("")]
    [InlineData("7")]
    [InlineData("a b")]
    [InlineData("5 3")]
    [InlineData("-3 4")]
    public async Task RangeThatMakesNoSense_IsIgnored(string range)
    {
        // Arrange
        var (app, host, _) = await StartAsync(1000);
        await using var disposeApp = app;

        // Act
        await ShowAsync(app, host, range);

        // Assert
        Rows(host).ShouldBe(Names(1, 10));
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task ItemsAddedAboveTheShownOnes_LeaveTheirRowsAlone()
    {
        // Arrange
        var (app, host, state) = await StartAsync(1000);
        await using var disposeApp = app;
        await ShowAsync(app, host, "100 105");
        var row = Row(host, "Walk 101");

        // Act
        state.Walks.InsertRange(0, Enumerable.Range(2001, 20).Select(HistoryState.CreateWalk));
        await RefreshAsync(app, host);

        // Assert
        Virtualize(host).Attribute("ItemIds").ShouldBe("1001-1020,1-1000");
        Rows(host).ShouldBe(Names(91, 116));
        Row(host, "Walk 101").ShouldBeSameAs(row);
    }

    [Fact]
    public async Task ItemAddedAtTheTop_ShowsThere()
    {
        // Arrange
        var (app, host, state) = await StartAsync(1000);
        await using var disposeApp = app;
        await ShowAsync(app, host, "0 4");

        // Act
        state.Walks.Insert(0, HistoryState.CreateWalk(2001));
        await RefreshAsync(app, host);

        // Assert
        Rows(host).ShouldBe(["Walk 2001", .. Names(1, 9)]);
    }

    [Fact]
    public async Task RemovedAndMovedItems_KeepTheOthersIds()
    {
        // Arrange
        var (app, host, state) = await StartAsync(8);
        await using var disposeApp = app;

        // Act
        state.Walks.RemoveAt(4);
        state.Walks.Reverse(0, 2);
        await RefreshAsync(app, host);

        // Assert
        Virtualize(host).Attribute("ItemIds").ShouldBe("2,1,3-4,6-8");
        Rows(host).ShouldBe(["Walk 2", "Walk 1", "Walk 3", "Walk 4", "Walk 6", "Walk 7", "Walk 8"]);
    }

    [Fact]
    public async Task EqualItems_EachHaveARowThatStays()
    {
        // Arrange
        var (app, host, state) = await StartAsync(2);
        await using var disposeApp = app;
        state.Walks.AddRange(HistoryState.CreateWalk(2), HistoryState.CreateWalk(2));
        await RefreshAsync(app, host);
        var ids = Virtualize(host).Attribute("ItemIds");

        // Act
        state.Walks.Insert(0, HistoryState.CreateWalk(5));
        await RefreshAsync(app, host);

        // Assert
        ids.ShouldBe("1-4");
        Virtualize(host).Attribute("ItemIds").ShouldBe("5,1-4");
        Rows(host).ShouldBe(["Walk 5", "Walk 1", "Walk 2", "Walk 2", "Walk 2"]);
    }

    [Theory]
    [InlineData(true, "1-5")]
    [InlineData(false, "1-2,6,4-5")]
    public async Task ChangedItem_IsTheSameRowWithAnItemKey(bool hasKey, string expectedIds)
    {
        // Arrange
        var (app, host, state) = await StartAsync(5, hasKey ? walk => walk.Number : null);
        await using var disposeApp = app;

        // Act
        state.Walks[2] = state.Walks[2] with { Name = "Long walk" };
        await RefreshAsync(app, host);

        // Assert
        Virtualize(host).Attribute("ItemIds").ShouldBe(expectedIds);
        Rows(host)[2].ShouldBe("Long walk");
    }

    [Fact]
    public async Task FewerItemsThanTheShownRange_ShowsTheirRows()
    {
        // Arrange
        var (app, host, state) = await StartAsync(1000);
        await using var disposeApp = app;
        await ShowAsync(app, host, "500 505");

        // Act
        state.Walks.RemoveRange(3, 997);
        await RefreshAsync(app, host);
        var few = Rows(host);
        state.Walks.Clear();
        await RefreshAsync(app, host);
        var none = Rows(host);
        state.Walks.Add(HistoryState.CreateWalk(7));
        await RefreshAsync(app, host);

        // Assert
        few.ShouldBe(Names(1, 3));
        none.ShouldBeEmpty();
        Rows(host).ShouldBe(["Walk 7"]);
        host.Errors.ShouldBeEmpty();
    }

    // The page has its reasons to draw it later, and the user scrolls in the meantime.
    [Fact]
    public async Task ItemsRemovedBehindTheListsBack_DontBreakScrolling()
    {
        // Arrange
        var (app, host, state) = await StartAsync(1000);
        await using var disposeApp = app;

        // Act
        state.Walks.RemoveRange(50, 950);
        await ShowAsync(app, host, "100 105");

        // Assert
        Virtualize(host).Attribute("ItemIds").ShouldBe("1-50");
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task ItemWithoutContent_HasAnEmptyRow()
    {
        // Arrange
        var (app, host, state) = await StartAsync(3);
        await using var disposeApp = app;

        // Act
        state.Walks[1] = state.Walks[1] with { IsHidden = true };
        await RefreshAsync(app, host);

        // Assert
        Virtualize(host).Children.Select(row => row.Children.Count).ShouldBe([1, 0, 1]);
    }

    [Fact]
    public async Task FewItemsLeft_AsksForMoreOnce()
    {
        // Arrange
        var (app, host, state) = await StartAsync(30);
        await using var disposeApp = app;

        // Act
        await ShowAsync(app, host, "18 23");
        var before = state.LoadCount;
        await ShowAsync(app, host, "19 24");
        await ShowAsync(app, host, "20 25");

        // Assert
        before.ShouldBe(0);
        state.LoadCount.ShouldBe(1);
    }

    [Fact]
    public async Task FewItemsLeft_AsksUntilThereAreEnough()
    {
        // Arrange
        var (app, host, state) = await StartAsync(30);
        await using var disposeApp = app;
        state.OnLoadMore = async () =>
        {
            await Task.Yield();
            state.Walks.AddRange(Enumerable.Range(state.Walks.Count + 1, 3).Select(HistoryState.CreateWalk));
        };

        // Act
        await ShowAsync(app, host, "24 29");

        // Assert
        state.LoadCount.ShouldBe(2);
        state.Walks.Count.ShouldBe(36);
        Virtualize(host).Attribute("ItemIds").ShouldBe("1-36");
    }

    [Fact]
    public async Task FailedLoad_IsTriedAgainAfterScrollingBack()
    {
        // Arrange
        var (app, host, state) = await StartAsync(30);
        await using var disposeApp = app;
        await ShowAsync(app, host, "24 29");

        // Act
        await ShowAsync(app, host, "10 15");
        await ShowAsync(app, host, "24 29");

        // Assert
        state.LoadCount.ShouldBe(2);
    }

    [Fact]
    public async Task LoadThatIsStillRunning_IsNotAskedForAgain_AndEveryEventEndsWithIt()
    {
        // Arrange
        var (app, host, state) = await StartAsync(30);
        await using var disposeApp = app;
        var loaded = new TaskCompletionSource();
        state.OnLoadMore = () => loaded.Task;
        var first = ShowAsync(app, host, "24 29");

        // Act
        var others = Task.WhenAll(ShowAsync(app, host, "10 15"), ShowAsync(app, host, "24 29"));
        var whileLoading = state.LoadCount;
        var hasEnded = others.IsCompleted;
        loaded.SetResult();
        await first;
        await others;

        // Assert
        whileLoading.ShouldBe(1);
        hasEnded.ShouldBeFalse();
    }

    [Fact]
    public async Task EmptyList_AsksForNothing()
    {
        // Act
        var (app, host, state) = await StartAsync(0);
        await using var disposeApp = app;

        // Assert
        state.LoadCount.ShouldBe(0);
        Virtualize(host).Children.ShouldBeEmpty();
        host.Errors.ShouldBeEmpty();
    }

    private static async Task<(WatchiousApp App, RecordingHost Host, HistoryState State)> StartAsync(int count, Func<Walk, object>? key = null)
    {
        var host = new RecordingHost();
        var state = new HistoryState { Walks = [.. Enumerable.Range(1, count).Select(HistoryState.CreateWalk)], Key = key };
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<VirtualizePage>();
        builder.Services.AddSingleton(state);
        var app = builder.Build();
        await app.StartAsync(host);
        return (app, host, state);
    }

    private static Task ShowAsync(WatchiousApp app, RecordingHost host, string range)
    {
        return app.DispatchEventAsync(Virtualize(host).Events["range"], "range", range);
    }

    private static Task RefreshAsync(WatchiousApp app, RecordingHost host)
    {
        return app.DispatchEventAsync(host.Button("Refresh").Events["click"], "click", null);
    }

    private static UiNode Virtualize(RecordingHost host)
    {
        return host.LastTree.Single("Virtualize");
    }

    private static UiNode Row(RecordingHost host, string name)
    {
        return Virtualize(host).Children.Single(row => row.Children[0].Content == name);
    }

    private static List<string?> Rows(RecordingHost host)
    {
        return [.. Virtualize(host).Children.Select(row => row.Children.FirstOrDefault()?.Content)];
    }

    private static IEnumerable<string> Names(int first, int last)
    {
        return Enumerable.Range(first, last - first + 1).Select(number => $"Walk {number}");
    }
}
