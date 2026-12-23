using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Essentials;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// The app's background tasks, and when each is due on watchOS.
public sealed class BackgroundTaskTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 18, 0, 0, TimeSpan.Zero);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "watchious-tests-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_folder, "Watchious", "background-tasks.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public async Task RunBackgroundTaskAsync_RunsTheTaskWithItsServicesAndToken()
    {
        // Arrange
        var log = new TaskLog();
        await using var app = CreateApp(log);
        using var cancellation = new CancellationTokenSource();

        // Act
        var isKnown = await app.RunBackgroundTaskAsync("sync", cancellation.Token);

        // Assert
        isKnown.ShouldBeTrue();
        log.Tokens.ShouldBe([cancellation.Token]);
        log.DisposedCount.ShouldBe(1);
    }

    [Fact]
    public async Task RunBackgroundTaskAsync_OfAnUnknownTask_ReturnsFalse()
    {
        // Arrange
        var log = new TaskLog();
        await using var app = CreateApp(log);

        // Act
        var isKnown = await app.RunBackgroundTaskAsync("old", CancellationToken.None);

        // Assert
        isKnown.ShouldBeFalse();
        log.Tokens.ShouldBeEmpty();
    }

    [Fact]
    public async Task RunBackgroundTaskAsync_OfOneThatThrows_ReportsIt()
    {
        // Arrange
        var errors = new RecordingErrorHandler();
        await using var app = CreateApp(new TaskLog { Exception = new InvalidOperationException("No server") }, errors);

        // Act
        var isKnown = await app.RunBackgroundTaskAsync("sync", CancellationToken.None);

        // Assert
        isKnown.ShouldBeTrue();
        errors.Exceptions.ShouldHaveSingleItem().Message.ShouldBe("No server");
    }

    [Fact]
    public async Task RunBackgroundTaskAsync_StoppedByTheWatch_IsNoError()
    {
        // Arrange
        var errors = new RecordingErrorHandler();
        using var cancellation = new CancellationTokenSource();
        await using var app = CreateApp(new TaskLog { WaitsForCancellation = true }, errors);

        // Act
        var run = app.RunBackgroundTaskAsync("sync", cancellation.Token);
        await cancellation.CancelAsync();
        await run;

        // Assert
        errors.Exceptions.ShouldBeEmpty();
    }

    [Fact]
    public void ThrowIfInvalid_TakesOnlyAddedTasksAtAPossiblePeriod()
    {
        // Arrange
        var registry = new BackgroundTaskRegistry();
        registry.Add("sync", _ => new RecordingTask(new TaskLog()));

        // Act
        var once = () => registry.ThrowIfInvalid(new BackgroundTaskRequest("sync", TimeSpan.Zero));
        var repeating = () => registry.ThrowIfInvalid(new BackgroundTaskRequest("sync", TimeSpan.FromMinutes(15)) { Repeats = true });
        var tooOften = () => registry.ThrowIfInvalid(new BackgroundTaskRequest("sync", TimeSpan.FromMinutes(14)) { Repeats = true });
        var unknown = () => registry.ThrowIfInvalid(new BackgroundTaskRequest("snyc", TimeSpan.Zero));

        // Assert
        once.ShouldNotThrow();
        repeating.ShouldNotThrow();
        tooOften.ShouldThrow<ArgumentException>();
        unknown.ShouldThrow<ArgumentException>().Message.ShouldContain("snyc");
    }

    [Fact]
    public void TakeDue_RemovesATaskThatRunsOnceAndMovesOnOneThatRepeats()
    {
        // Arrange
        new BackgroundTaskSchedule(FilePath).Add(new BackgroundTaskRequest("once", TimeSpan.FromMinutes(10)), Now);
        new BackgroundTaskSchedule(FilePath).Add(new BackgroundTaskRequest("often", TimeSpan.FromMinutes(20)) { Repeats = true }, Now);
        new BackgroundTaskSchedule(FilePath).Add(new BackgroundTaskRequest("later", TimeSpan.FromHours(2)), Now);
        var schedule = new BackgroundTaskSchedule(FilePath);

        // Act
        var early = schedule.TakeDue(Now.AddMinutes(9), hasNetwork: true, isCharging: true);
        var due = schedule.TakeDue(Now.AddMinutes(30), hasNetwork: true, isCharging: true);
        var again = schedule.TakeDue(Now.AddMinutes(31), hasNetwork: true, isCharging: true);

        // Assert
        early.ShouldBeEmpty();
        due.ShouldBe(["once", "often"], ignoreOrder: true);
        again.ShouldBeEmpty();
        schedule.FindNextDueTime().ShouldBe(Now.AddMinutes(50));
    }

    [Theory]
    [InlineData(false, false, new[] { "free" })]
    [InlineData(true, false, new[] { "free", "network" })]
    [InlineData(false, true, new[] { "free", "charger" })]
    [InlineData(true, true, new[] { "free", "network", "charger" })]
    public void TakeDue_LeavesATaskWhoseConditionsArentMet(bool hasNetwork, bool isCharging, string[] expected)
    {
        // Arrange
        var schedule = new BackgroundTaskSchedule(FilePath);
        schedule.Add(new BackgroundTaskRequest("free", TimeSpan.Zero), Now);
        schedule.Add(new BackgroundTaskRequest("network", TimeSpan.Zero) { RequiresNetwork = true }, Now);
        schedule.Add(new BackgroundTaskRequest("charger", TimeSpan.Zero) { RequiresCharging = true }, Now);

        // Act
        var due = schedule.TakeDue(Now, hasNetwork, isCharging);
        var rest = schedule.TakeDue(Now, hasNetwork: true, isCharging: true);

        // Assert
        due.ShouldBe(expected, ignoreOrder: true);
        due.Concat(rest).ShouldBe(["free", "network", "charger"], ignoreOrder: true);
    }

    [Fact]
    public void Add_OfTheSameRepeatingRequest_KeepsItsTime()
    {
        // Arrange
        var schedule = new BackgroundTaskSchedule(FilePath);
        var request = new BackgroundTaskRequest("sync", TimeSpan.FromMinutes(30)) { Repeats = true };
        schedule.Add(request, Now);

        // Act
        schedule.Add(request with { }, Now.AddMinutes(20));
        var kept = schedule.FindNextDueTime();
        schedule.Add(request with { RequiresNetwork = true }, Now.AddMinutes(20));
        var changed = schedule.FindNextDueTime();

        // Assert
        kept.ShouldBe(Now.AddMinutes(30));
        changed.ShouldBe(Now.AddMinutes(50));
    }

    [Fact]
    public void Remove_OfTheOnlyTask_LeavesNothingDue()
    {
        // Arrange
        var schedule = new BackgroundTaskSchedule(FilePath);
        schedule.Add(new BackgroundTaskRequest("sync", TimeSpan.Zero), Now);

        // Act
        schedule.Remove("sync");

        // Assert
        schedule.FindNextDueTime().ShouldBeNull();
        schedule.TakeDue(Now, hasNetwork: true, isCharging: true).ShouldBeEmpty();
    }

    private static WatchiousApp CreateApp(TaskLog log, RecordingErrorHandler? errors = null)
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.UseWatchiousApp<ReadingPage>();
        builder.AddBackgroundTask<RecordingTask>("sync");
        builder.Services.AddSingleton(log);
        builder.Services.AddSingleton<IWatchiousErrorHandler>(errors ?? new RecordingErrorHandler());
        return builder.Build();
    }

    private sealed class TaskLog
    {
        public List<CancellationToken> Tokens { get; } = [];

        public int DisposedCount { get; set; }

        public Exception? Exception { get; init; }

        public bool WaitsForCancellation { get; init; }
    }

    private sealed class RecordingTask(TaskLog log) : IBackgroundTask, IDisposable
    {
        public async Task RunAsync(CancellationToken cancellationToken)
        {
            log.Tokens.Add(cancellationToken);
            if (log.Exception is not null)
            {
                throw log.Exception;
            }

            if (log.WaitsForCancellation)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
        }

        public void Dispose()
        {
            log.DisposedCount++;
        }
    }
}
