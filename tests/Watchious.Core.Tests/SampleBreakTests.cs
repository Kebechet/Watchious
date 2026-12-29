using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Glance;
using Watchious.Push;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// What the documentation says of updates from the phone and from a server, with the sample.
public sealed class SampleBreakTests
{
    [Fact]
    public async Task EndFromThePhone_IsOnTheWatchFaceAndOnTheCard()
    {
        // Arrange
        var watchFace = new FakeWatchFace();
        await using var watch = await StartAsync(watchFace, "/");
        var end = DateTimeOffset.UtcNow.AddMinutes(5);

        // Act
        watch.Phone.Send(PhoneMessageKind.UserInfo, new Dictionary<string, string> { ["break"] = end.ToString("O") });

        // Assert
        await GlanceFakes.WaitUntilAsync(() => ReadEndOnTheCard(watchFace) is not null);
        ReadEndOnTheFace(watchFace).ShouldBe(end.ToUnixTimeMilliseconds());
        ReadEndOnTheCard(watchFace).ShouldBe(end.ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task EndFromThePhone_IsOnTheOpenPage()
    {
        // Arrange
        await using var watch = await StartAsync(new FakeWatchFace(), "/break");

        // Act
        watch.Phone.Send(PhoneMessageKind.UserInfo, new Dictionary<string, string> { ["break"] = DateTimeOffset.UtcNow.AddMinutes(5).ToString("O") });
        await watch.WaitForAsync<Button>("End", cancellationToken: TestContext.Current.CancellationToken);
        watch.Phone.Send(PhoneMessageKind.UserInfo, new Dictionary<string, string> { ["break"] = "" });

        // Assert
        (await watch.WaitForAsync<Button>("5 min", cancellationToken: TestContext.Current.CancellationToken)).ShouldNotBeNull();
    }

    [Fact]
    public async Task EndFromAServer_IsOnTheWatchFaceAndOnTheCard()
    {
        // Arrange
        var watchFace = new FakeWatchFace();
        await using var watch = await StartAsync(watchFace, "/");
        var end = DateTimeOffset.UtcNow.AddMinutes(5);
        var push = new PushMessage(null, null, new Dictionary<string, string> { ["break"] = end.ToString("O") });

        // Act
        foreach (var handler in watch.Services.GetServices<IPushHandler>())
        {
            await handler.OnReceivedAsync(push, TestContext.Current.CancellationToken);
        }

        // Assert
        ReadEndOnTheFace(watchFace).ShouldBe(end.ToUnixTimeMilliseconds());
        ReadEndOnTheCard(watchFace).ShouldBe(end.ToUnixTimeMilliseconds());
    }

    private static Task<TestWatch> StartAsync(FakeWatchFace watchFace, string route)
    {
        return TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions
        {
            Route = route,
            ConfigureServices = services => services.AddSingleton<ISimulatedWatchFace>(watchFace),
        });
    }

    private static long? ReadEndOnTheFace(FakeWatchFace watchFace)
    {
        return ComplicationData.Read(watchFace.Complications.GetValueOrDefault(BreakComplication.Id))?.Entries[0].Text.End;
    }

    private static long? ReadEndOnTheCard(FakeWatchFace watchFace)
    {
        return GlanceCardData.Read(watchFace.Cards.GetValueOrDefault(TodayCard.Id))?.Entries[0].Body?.End;
    }
}
