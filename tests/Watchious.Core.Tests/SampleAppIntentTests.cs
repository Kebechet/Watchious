using System.Reflection;
using Kebechet.Types.Health.Enums;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.AppIntents;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Glance;
using Watchious.Health;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// What Siri runs of the sample.
public sealed class SampleAppIntentTests
{
    [Fact]
    public async Task AddTap_IsOnTheOpenPage_OnTheWatchFace_AndOnTheCard()
    {
        // Arrange
        var watchFace = new FakeWatchFace();
        await using var watch = await StartAsync(watchFace);
        await watch.Find<Button>("+1").TapAsync();

        // Act
        var result = await PerformAsync<AddTap>(watch);

        // Assert
        result.ShouldBe(new AppIntentResult("2 of 20 taps"));
        (await watch.WaitForAsync<Label>("Count: 2")).IsShown.ShouldBeTrue();
        ComplicationData.Read(watchFace.Complications.GetValueOrDefault(TapsComplication.Id))!.Entries.Single().Value.ShouldBe(2);
        GlanceCardData.Read(watchFace.Cards.GetValueOrDefault(TodayCard.Id))!.Entries[0].Value.ShouldBe(2);
    }

    [Fact]
    public async Task ClosedPage_NoLongerHearsOfTaps()
    {
        // Arrange
        var watch = await StartAsync(new FakeWatchFace());
        var taps = watch.Services.GetRequiredService<Taps>();
        var listeners = typeof(Taps).GetField(nameof(Taps.Changed), BindingFlags.Instance | BindingFlags.NonPublic)!;
        var before = listeners.GetValue(taps);

        // Act
        await watch.DisposeAsync();

        // Assert
        before.ShouldNotBeNull();
        listeners.GetValue(taps).ShouldBeNull();
    }

    [Fact]
    public async Task StartBreak_StartsOneOfFiveMinutes()
    {
        // Arrange
        await using var watch = await StartAsync(new FakeWatchFace());
        var before = DateTimeOffset.UtcNow;

        // Act
        var result = await PerformAsync<StartBreak>(watch);

        // Assert
        result.ShouldBe(new AppIntentResult("Your break ends in 5 minutes."));
        var end = watch.Services.GetRequiredService<Breaks>().End;
        end.ShouldNotBeNull();
        end.Value.ShouldBe(before.AddMinutes(5), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task StartRun_RecordsARun_AndOpensItsPage()
    {
        // Arrange
        await using var watch = await StartAsync(new FakeWatchFace());
        var health = watch.Services.GetRequiredService<IHealthService>();

        // Act
        var result = await PerformAsync<StartRun>(watch);
        var active = await health.Activity.GetActive();
        var again = await PerformAsync<StartRun>(watch);

        // Assert
        result.ShouldBe(new AppIntentResult("Your run has started.") { Route = "/workout" });
        active.ShouldNotBeNull();
        active.ActivityType.ShouldBe(ActivityType.Running);
        again.ShouldBe(result);
        var session = await health.Activity.GetActive();
        session!.Id.ShouldBe(active.Id);
    }

    private static Task<TestWatch> StartAsync(FakeWatchFace watchFace)
    {
        return TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions
        {
            Platform = WatchPlatform.watchOS,
            ConfigureServices = services => services.AddSingleton<ISimulatedWatchFace>(watchFace),
        });
    }

    private static Task<AppIntentResult> PerformAsync<TIntent>(TestWatch watch) where TIntent : IAppIntent
    {
        return watch.Services.GetRequiredService<TIntent>().PerformAsync(TestContext.Current.CancellationToken);
    }
}
