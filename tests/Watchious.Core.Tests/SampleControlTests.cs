using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Navigation;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// The sample's sound as a toggle in the Control Center.
public sealed class SampleControlTests
{
    [Fact]
    public async Task Sound_IsTheSameOnTheOpenPageAndInTheControlCenter()
    {
        // Arrange
        var watchFace = new FakeWatchFace();
        await using var watch = await StartAsync(watchFace);
        await GlanceFakes.WaitUntilAsync(() => watchFace.Toggles.GetValueOrDefault(SoundToggle.Id)?.Contains("\"isOn\":true") == true);
        var sound = watch.Find<Toggle>("Sound");

        // Act
        var before = sound.IsOn;
        await watchFace.SetToggle!(SoundToggle.Id, false);
        await watch.WaitForAsync("Turn on Sound to change these.", cancellationToken: TestContext.Current.CancellationToken);
        var after = sound.IsOn;
        await sound.TapAsync();

        // Assert
        before.ShouldBeTrue();
        after.ShouldBeFalse();
        await GlanceFakes.WaitUntilAsync(() => watchFace.Toggles[SoundToggle.Id].Contains("\"isOn\":true"));
        watch.Services.GetRequiredService<WorkoutSound>().IsOn.ShouldBeTrue();
    }

    [Fact]
    public async Task ClosedPage_NoLongerHearsOfTheSound()
    {
        // Arrange
        await using var watch = await StartAsync(new FakeWatchFace());
        var sound = watch.Services.GetRequiredService<WorkoutSound>();
        var listeners = typeof(WorkoutSound).GetField(nameof(WorkoutSound.Changed), BindingFlags.Instance | BindingFlags.NonPublic)!;
        var before = listeners.GetValue(sound);

        // Act
        await watch.GoBackAsync();

        // Assert
        before.ShouldNotBeNull();
        listeners.GetValue(sound).ShouldBeNull();
    }

    private static Task<TestWatch> StartAsync(FakeWatchFace watchFace)
    {
        return TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions
        {
            Platform = WatchPlatform.watchOS,
            Route = "/settings",
            ConfigureServices = services => services.AddSingleton<ISimulatedWatchFace>(watchFace),
        });
    }
}
