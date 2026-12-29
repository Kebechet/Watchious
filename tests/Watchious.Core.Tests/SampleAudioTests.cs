using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Watchious.Audio;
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
            await watch.WaitForAsync<Button>("Stop", cancellationToken: TestContext.Current.CancellationToken);
            _clock.Advance(TimeSpan.FromSeconds(3));
            await watch.Find<Button>("Stop").TapAsync();
            await (await watch.WaitForAsync<Button>("Play 3 s", cancellationToken: TestContext.Current.CancellationToken)).TapAsync();
            await watch.WaitForAsync<Label>("Playing", cancellationToken: TestContext.Current.CancellationToken);
            _clock.Advance(TimeSpan.FromSeconds(3));
            _simulatedWatch.Tick();
            await watch.WaitForAsync<Button>("Record", cancellationToken: TestContext.Current.CancellationToken);
        }

        await using var nextWatch = await StartAsync("/memo");
        await nextWatch.WaitForAsync<Button>("Play 3 s", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Directory.GetFiles(_folder).Select(Path.GetFileName).ShouldBe(["memo.m4a"]);
    }

    [Fact]
    public async Task SecondMemo_ReplacesTheFirst()
    {
        // Arrange
        await using var watch = await StartAsync("/memo");
        await RecordAsync(watch, seconds: 3);

        // Act
        await RecordAsync(watch, seconds: 5);

        // Assert
        await watch.WaitForAsync<Button>("Play 5 s", cancellationToken: TestContext.Current.CancellationToken);
        Directory.GetFiles(_folder).Length.ShouldBe(1);
    }

    [Fact]
    public async Task NextMemo_WaitsUntilTheLastOneIsSaved()
    {
        // Arrange
        var backend = new FakeAudioBackend { CanRecordInBackground = true };
        await using var watch = await StartAsync("/memo", backend: backend);
        await watch.Find<Button>("Record").TapAsync();
        await watch.WaitForAsync<Button>("Stop", cancellationToken: TestContext.Current.CancellationToken);
        var recording = backend.Recordings.ShouldHaveSingleItem();
        await File.WriteAllBytesAsync(recording.FilePath, [1], TestContext.Current.CancellationToken);
        var ending = new TaskCompletionSource();
        recording.Ending = ending.Task;

        // Act
        await watch.Find<Button>("Stop").TapAsync();
        var isEnabledWhileSaving = watch.Find<Button>("Record").IsEnabled;
        ending.SetResult();
        await watch.WaitForAsync<Button>("Play 2 s", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        isEnabledWhileSaving.ShouldBeFalse();
        watch.Find<Button>("Record").IsEnabled.ShouldBeTrue();
    }

    [Fact]
    public async Task Memo_ThatIsInterrupted_IsKept_AndThePageSaysWhy()
    {
        // Arrange
        var backend = new FakeAudioBackend { CanRecordInBackground = true };
        await using var watch = await StartAsync("/memo", backend: backend);
        await watch.Find<Button>("Record").TapAsync();
        await watch.WaitForAsync<Button>("Stop", cancellationToken: TestContext.Current.CancellationToken);
        var recording = backend.Recordings.ShouldHaveSingleItem();
        await File.WriteAllBytesAsync(recording.FilePath, [1], TestContext.Current.CancellationToken);

        // Act
        recording.Interrupt();

        // Assert
        await watch.WaitForAsync("The watch ended the recording.", cancellationToken: TestContext.Current.CancellationToken);
        await watch.WaitForAsync<Button>("Play 2 s", cancellationToken: TestContext.Current.CancellationToken);
        recording.Stops.ShouldBe(1);
    }

    [Fact]
    public async Task LeavingThePage_EndsTheRecording()
    {
        // Arrange
        var backend = new FakeAudioBackend { CanRecordInBackground = true };
        await using (var watch = await StartAsync("/memo", backend: backend))
        {
            await watch.Find<Button>("Record").TapAsync();
            await watch.WaitForAsync<Button>("Stop", cancellationToken: TestContext.Current.CancellationToken);

            // Act
        }

        // Assert
        backend.Recordings.ShouldHaveSingleItem().Stops.ShouldBe(1);
    }

    [Fact]
    public async Task Memo_WithoutThePermission_SaysSo()
    {
        // Arrange
        await using var watch = await StartAsync("/memo", new TestDevice { PermissionAnswer = PermissionStatus.Denied });

        // Act
        await watch.Find<Button>("Record").TapAsync();

        // Assert
        await watch.WaitForAsync("The user doesn't allow the microphone.", cancellationToken: TestContext.Current.CancellationToken);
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
        await watch.WaitForAsync<Button>("Reset", cancellationToken: TestContext.Current.CancellationToken);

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

    private async Task RecordAsync(TestWatch watch, int seconds)
    {
        await watch.Find<Button>("Record").TapAsync();
        await watch.WaitForAsync<Button>("Stop");
        _clock.Advance(TimeSpan.FromSeconds(seconds));
        await watch.Find<Button>("Stop").TapAsync();
        await watch.WaitUntilAsync(() => watch.Find<Button>("Record").IsEnabled);
    }

    private Task<TestWatch> StartAsync(string route, TestDevice? device = null, FakeAudioBackend? backend = null)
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
                if (backend is not null)
                {
                    services.AddSingleton<IAudioManager>(provider => new AudioManager(
                        backend, new FakePermissions(), provider.GetRequiredService<IFileSystem>(), new FakeAppLifecycle(), TestWatchEvents.Unguarded,
                        NullLogger<AudioManager>.Instance));
                }
            },
        });
    }
}
