using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Essentials;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public class WatchEventsTests
{
    private readonly List<(string EventName, Exception Exception)> _failures = [];
    private readonly WatchEvents _events;

    public WatchEventsTests()
    {
        _events = new WatchEvents((eventName, exception) =>
        {
            lock (_failures)
            {
                _failures.Add((eventName, exception));
            }
        });
    }

    private event EventHandler<int>? ReadingChanged;

    private event EventHandler? Changed;

    [Fact]
    public void Raise_HandlerThatThrows_IsReportedAndTheNextOneStillRuns()
    {
        // Arrange
        var received = new List<int>();
        ReadingChanged += (_, reading) => received.Add(reading);
        ReadingChanged += (_, _) => throw new InvalidOperationException("Handler failed");
        ReadingChanged += (_, reading) => received.Add(reading * 10);

        // Act
        _events.Raise(ReadingChanged, this, 7);

        // Assert
        received.ShouldBe([7, 70]);
        var failure = _failures.ShouldHaveSingleItem();
        failure.EventName.ShouldBe("WatchEventsTests.ReadingChanged");
        failure.Exception.Message.ShouldBe("Handler failed");
    }

    [Fact]
    public void Raise_EventWithoutArguments_IsGuardedToo()
    {
        // Arrange
        Changed += (_, _) => throw new InvalidOperationException("Handler failed");

        // Act
        _events.Raise(Changed, this);

        // Assert
        _failures.ShouldHaveSingleItem().EventName.ShouldBe("WatchEventsTests.Changed");
    }

    [Fact]
    public void Raise_WithoutSubscribers_DoesNothing()
    {
        // Act
        _events.Raise(ReadingChanged, this, 7);

        // Assert
        _failures.ShouldBeEmpty();
    }

    [Fact]
    public async Task Raise_AsyncHandlerThatThrowsAfterAnAwait_IsReported()
    {
        // Arrange
        var throwing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ReadingChanged += async (_, _) =>
        {
            await throwing.Task;
            throw new InvalidOperationException("Late handler failed");
        };

        // Act
        _events.Raise(ReadingChanged, this, 7);
        throwing.SetResult();

        // Assert
        await WaitForAsync(() => _failures.Count == 1);
        _failures[0].EventName.ShouldBe("WatchEventsTests.ReadingChanged");
        _failures[0].Exception.Message.ShouldBe("Late handler failed");
    }

    [Fact]
    public async Task Raise_AsyncHandler_ContinuesInTheContextTheEventCameFrom()
    {
        // Arrange
        var platform = new CountingContext();
        var continued = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ReadingChanged += async (_, _) =>
        {
            await Task.Yield();
            continued.SetResult();
        };
        var previous = SynchronizationContext.Current;

        // Act
        SynchronizationContext.SetSynchronizationContext(platform);
        _events.Raise(ReadingChanged, this, 7);
        var contextAfterwards = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(previous);
        await continued.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Assert
        platform.PostCount.ShouldBe(1);
        contextAfterwards.ShouldBe(platform);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task App_ReportsAFailedHandlerAndShowsItInADebugBuildOnly(bool isDebug, int shownErrors)
    {
        // Arrange
        var host = new RecordingHost();
        var log = new RecordingLoggerProvider();
        var errors = new RecordingErrorHandler();
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<StaticPage>();
        builder.Services.AddSingleton(new PlatformBuild(isDebug));
        builder.Services.AddSingleton<IWatchiousErrorHandler>(errors);
        builder.Logging.AddProvider(log);
        await using var app = builder.Build();
        await app.StartAsync(host);
        ReadingChanged += (_, _) => throw new InvalidOperationException("Handler failed");

        // Act
        app.Services.GetRequiredService<WatchEvents>().Raise(ReadingChanged, this, 7);

        // Assert
        errors.Exceptions.ShouldHaveSingleItem().Message.ShouldBe("Handler failed");
        log.Entries.ShouldHaveSingleItem().Message.ShouldBe("A handler of WatchEventsTests.ReadingChanged threw.");
        host.ReportedErrors.Count.ShouldBe(shownErrors);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    private sealed class CountingContext : SynchronizationContext
    {
        private int _postCount;

        public int PostCount => _postCount;

        public override void Post(SendOrPostCallback callback, object? state)
        {
            Interlocked.Increment(ref _postCount);
            base.Post(callback, state);
        }
    }
}
