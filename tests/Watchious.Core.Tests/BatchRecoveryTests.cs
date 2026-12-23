using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Protocol;
using Watchious.Samples.Counter;
using Xunit;

namespace Watchious.Core.Tests;

public class BatchRecoveryTests
{
    [Fact]
    public async Task FailedBatch_TheHostGetsTheWholeTreeAgainAndTheNextTapWorks()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CounterApp.CreateWatchiousApp();
        await app.StartAsync(host);
        await ClickAsync(app, host.Button("+1"));
        host.BatchesToBreak = 1;

        // Act
        await ClickAsync(app, host.Button("+1"));
        var recovery = host.LastBatch;
        await ClickAsync(app, host.Button("+1"));

        // Assert
        recovery[0].Operation.ShouldBe(PatchOperation.Reset);
        recovery.Count(patch => patch.Operation == PatchOperation.Reset).ShouldBe(1);
        host.LastTree.Descendants().ShouldContain(node => node.Type == "Label" && node.Content == "Count: 3");
        host.LastBatch.ShouldHaveSingleItem().Operation.ShouldBe(PatchOperation.SetText);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task FailedFirstBatch_TheAppStillShows()
    {
        // Arrange
        var host = new RecordingHost { BatchesToBreak = 1 };
        await using var app = CounterApp.CreateWatchiousApp();

        // Act
        await app.StartAsync(host);

        // Assert
        host.Button("+1").ShouldNotBeNull();
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task FailedBatch_IsLoggedWithTheHostsReason()
    {
        // Arrange
        var log = new RecordingLoggerProvider();
        var host = new RecordingHost { BatchesToBreak = 1 };
        await using var app = CreateApp<StaticPage>(new PageState(), builder => builder.Logging.AddProvider(log));

        // Act
        await app.StartAsync(host);

        // Assert
        var entry = log.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Error);
        entry.Exception.ShouldNotBeNull().Message.ShouldBe($"No node {uint.MaxValue}.");
    }

    // Two runs of the same page with the same changes: one whose batches fail now and then, and one whose never do.
    [Theory]
    [InlineData(typeof(KeyedListPage))]
    [InlineData(typeof(UnkeyedListPage))]
    [InlineData(typeof(ClosureListPage))]
    [InlineData(typeof(ChangingPage))]
    public async Task RandomChanges_WithFailedBatches_TheTreeIsTheSameAsWithoutThem(Type pageType)
    {
        // Arrange
        var random = new Random(20261223);
        var goodState = new PageState { Items = ["i0", "i1!"] };
        var brokenState = new PageState { Items = ["i0", "i1!"] };
        var goodHost = new RecordingHost();
        var brokenHost = new RecordingHost();
        await using var goodApp = CreateApp(pageType, goodState);
        await using var brokenApp = CreateApp(pageType, brokenState);
        await goodApp.StartAsync(goodHost);
        await brokenApp.StartAsync(brokenHost);

        for (var step = 0; step < 100; step++)
        {
            string[] items = [.. Enumerable.Range(0, 8).Where(_ => random.Next(2) == 0).OrderBy(_ => random.Next()).Select(item => $"i{item}" + (item % 3 == 0 ? "!" : ""))];
            foreach (var state in new[] { goodState, brokenState })
            {
                state.Items = [.. items];
                state.Flag = step % 2 == 0;
                state.Text = $"step {step / 3}";
            }

            brokenHost.BatchesToBreak = random.Next(3) == 0 ? 1 : 0;

            // Act
            await ClickAsync(goodApp, goodHost.Button("Refresh"));
            await ClickAsync(brokenApp, brokenHost.Button("Refresh"));

            // Assert
            brokenHost.LastTree.Describe().ShouldBe(goodHost.LastTree.Describe(), $"step {step}");
        }

        brokenHost.Batches.Count(batch => batch[0].Operation == PatchOperation.Reset).ShouldBeGreaterThan(5);
        brokenHost.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task BatchesOnTheirWayBehindAFailedOne_AreRecoveredByOneRedraw()
    {
        // Arrange
        var host = new DeferredHost();
        await using var app = CounterApp.CreateWatchiousApp();
        await app.StartAsync(host).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        host.ApplyPending();
        var button = host.Button("+1");
        await ClickAsync(app, button);
        await ClickAsync(app, button);
        await ClickAsync(app, button);
        host.PendingCount.ShouldBe(3);
        host.BatchesToBreak = 1;

        // Act
        host.ApplyPending();
        await WaitForAsync(() => host.PendingCount > 0);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        var redraws = host.PendingCount;
        host.ApplyPending();

        // Assert
        redraws.ShouldBe(1);
        host.Tree.Root.Descendants().ShouldContain(node => node.Type == "Label" && node.Content == "Count: 3");
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task TapOnAButtonOfTheFailedTree_ReachesItsHandlerUntilTheRedrawIsShown()
    {
        // Arrange
        var host = new DeferredHost();
        var state = new PageState { Items = ["a", "b"] };
        await using var app = CreateApp<ClosureListPage>(state);
        await app.StartAsync(host).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        host.ApplyPending();
        var shownId = host.Button("a").Events["click"];
        await ClickAsync(app, host.Button("Refresh"));
        host.BatchesToBreak = 1;
        host.ApplyPending();
        await WaitForAsync(() => host.PendingCount > 0);

        // Act
        await app.DispatchEventAsync(shownId, "click", null);

        // Assert
        state.Text.ShouldBe("a");
        host.ApplyPending();
        host.Button("a").Events["click"].ShouldNotBe(shownId);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task FailedRedraw_IsReportedOnceAndNotTriedAgain()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CounterApp.CreateWatchiousApp();
        await app.StartAsync(host);
        var button = host.Button("+1");
        host.Batches.Clear();
        host.BatchesToBreak = int.MaxValue;

        // Act
        await ClickAsync(app, button);
        await ClickAsync(app, button);

        // Assert
        host.ReportedErrors.ShouldHaveSingleItem().InnerException.ShouldNotBeNull();
        host.Batches.Count(batch => batch[0].Operation == PatchOperation.Reset).ShouldBe(1);
    }

    private static WatchiousApp CreateApp<TPage>(PageState state, Action<WatchiousAppBuilder>? configure = null)
        where TPage : IComponent
    {
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<TPage>();
        builder.Services.AddSingleton(state);
        configure?.Invoke(builder);
        return builder.Build();
    }

    private static WatchiousApp CreateApp(Type pageType, PageState state)
    {
        return pageType switch
        {
            _ when pageType == typeof(KeyedListPage) => CreateApp<KeyedListPage>(state),
            _ when pageType == typeof(UnkeyedListPage) => CreateApp<UnkeyedListPage>(state),
            _ when pageType == typeof(ClosureListPage) => CreateApp<ClosureListPage>(state),
            _ => CreateApp<ChangingPage>(state),
        };
    }

    private static Task ClickAsync(WatchiousApp app, UiNode button)
    {
        return app.DispatchEventAsync(button.Events["click"], "click", null);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }
}
