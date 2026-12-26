using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Watchious.Essentials;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

// The preview's stand-in for IRuntimeSession, with a shortened session.
public sealed class PreviewSessionTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task ASession_RaisesExpiringThenEnded()
    {
        // Arrange
        using var session = CreateSession(RuntimeSessionKind.Mindfulness, TimeSpan.FromMilliseconds(100));
        var events = new List<string>();
        var hasEnded = new TaskCompletionSource();
        session.Expiring += (_, _) => events.Add("Expiring");
        session.Ended += (_, args) =>
        {
            events.Add($"Ended: {args.Reason}");
            hasEnded.SetResult();
        };

        // Act
        await session.StartAsync();
        await hasEnded.Task.WaitAsync(Patience, TestContext.Current.CancellationToken);

        // Assert
        events.ShouldBe(["Expiring", "Ended: Expired"]);
        session.State.ShouldBe(RuntimeSessionState.None);
    }

    [Fact]
    public async Task AnAlarm_StartsAtItsTime()
    {
        // Arrange
        var started = new TaskCompletionSource<RuntimeSessionState>();
        using var session = CreateSession(RuntimeSessionKind.SmartAlarm, null, new Handler(started));

        // Act
        await session.StartAsync(new RuntimeSessionRequest { StartAt = DateTimeOffset.Now.AddMilliseconds(100) });
        var stateBefore = session.State;
        var stateInHandler = await started.Task.WaitAsync(Patience, TestContext.Current.CancellationToken);

        // Assert
        stateBefore.ShouldBe(RuntimeSessionState.Scheduled);
        stateInHandler.ShouldBe(RuntimeSessionState.Running);
    }

    [Fact]
    public async Task Stop_KeepsItFromExpiring()
    {
        // Arrange
        using var session = CreateSession(RuntimeSessionKind.SelfCare, TimeSpan.FromMilliseconds(100));
        var reasons = new List<RuntimeSessionEndReason>();
        session.Ended += (_, args) => reasons.Add(args.Reason);
        await session.StartAsync();

        // Act
        session.Stop();
        await Task.Delay(TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken);

        // Assert
        reasons.ShouldBe([RuntimeSessionEndReason.Stopped]);
    }

    private static PreviewRuntimeSession CreateSession(RuntimeSessionKind kind, TimeSpan? duration, IRuntimeSessionHandler? handler = null)
    {
        var services = new ServiceCollection();
        if (handler is not null)
        {
            services.AddSingleton(handler);
        }

        return new PreviewRuntimeSession(services.BuildServiceProvider(), TestWatchEvents.Unguarded, NullLoggerFactory.Instance, PreviewPlatform.WearOS, kind, TimeProvider.System, duration);
    }

    private sealed class Handler(TaskCompletionSource<RuntimeSessionState> started) : IRuntimeSessionHandler
    {
        public Task OnStartedAsync(IRuntimeSession session)
        {
            started.SetResult(session.State);
            return Task.CompletedTask;
        }
    }
}
