using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// The sample's voice memo and the beep of its timer, with the preview's audio.
public sealed class SampleAudioTests : IDisposable
{
    private static readonly string AppFiles = Path.Combine(
        HostCoverageTests.FindRepositoryRoot(), "samples", "Watchious.Samples.Counter.App", "Resources", "Raw");

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-memo").FullName;
    private readonly RecordingLoggerProvider _logs = new();
    private readonly ManualClock _clock = new();
    private readonly FakeSimulatedWatch _simulatedWatch;

    public SampleAudioTests()
    {
        _simulatedWatch = new FakeSimulatedWatch { Clock = _clock, CanRecordInBackground = true };
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Memo_IsRecordedAndPlayed_AndIsThereTheNextTime()
    {
        // Arrange
        await using (var watch = await StartAsync("/memo"))
        {
            // Act
            await watch.Find<Button>("Record").TapAsync();
            await watch.WaitForAsync<Button>("Stop");
            _clock.Advance(TimeSpan.FromSeconds(3));
            await watch.Find<Button>("Stop").TapAsync();
            await (await watch.WaitForAsync<Button>("Play 3 s")).TapAsync();
            await watch.WaitForAsync<Label>("Playing");
            _clock.Advance(TimeSpan.FromSeconds(3));
            _simulatedWatch.Tick();
            await watch.WaitForAsync<Button>("Record");
        }

        await using var nextWatch = await StartAsync("/memo");
        await nextWatch.WaitForAsync<Button>("Play 3 s");

        // Assert
        Directory.GetFiles(_folder).Select(Path.GetFileName).ShouldBe(["memo.m4a"]);
    }

    [Fact]
    public async Task Memo_WithoutThePermission_SaysSo()
    {
        // Arrange
        await using var watch = await StartAsync("/memo", new TestDevice { PermissionAnswer = PermissionStatus.Denied });

        // Act
        await watch.Find<Button>("Record").TapAsync();

        // Assert
        await watch.WaitForAsync("The user doesn't allow the microphone.");
        watch.Find<Button>("Record").ShouldNotBeNull();
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public async Task Timer_BeepsAtItsEnd(int minutes, bool isBeeping)
    {
        // Arrange
        await using var watch = await StartAsync("/timer");
        await watch.Find<Button>("Start").TapAsync();
        await watch.WaitForAsync<Button>("Reset");

        // Act
        _clock.Advance(TimeSpan.FromMinutes(minutes));

        // Assert
        if (isBeeping)
        {
            await _logs.WaitForAsync(entry => entry.Message == $"Plays a sound of {0.6:F1} s");
        }
        else
        {
            _logs.Entries.ShouldNotContain(entry => entry.Message.StartsWith("Plays"));
        }
    }

    private Task<TestWatch> StartAsync(string route, TestDevice? device = null)
    {
        return TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions
        {
            Route = route,
            Device = device ?? new TestDevice(),
            ConfigureServices = services =>
            {
                services.AddSingleton<IFileSystem>(new FolderFileSystem(_folder, AppFiles));
                services.AddLogging(logging => logging.AddProvider(_logs));
                services.AddSingleton<TimeProvider>(_clock);
                services.AddSingleton<ISimulatedWatch>(_simulatedWatch);
            },
        });
    }
}
