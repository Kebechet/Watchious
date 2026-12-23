using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Essentials;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// What IRuntimeSession does the same on every watch: its states, its stored alarm, and when an alarm rings.
public sealed class RuntimeSessionTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 22, 0, 0, TimeSpan.Zero);
    private static readonly RuntimeSessionRequest Alarm = new() { StartAt = Now.AddHours(8), Text = "Wake up", Route = "/session" };

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "watchious-tests-" + Guid.NewGuid().ToString("N"));
    private readonly ManualClock _clock = new() { Now = Now };
    private readonly List<string> _errors = [];

    private string FilePath => Path.Combine(_folder, "Watchious", "session.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public async Task StartAsync_WithoutAKindInTheCsproj_NamesTheProperty()
    {
        // Arrange
        var session = CreateSession(kind: null);

        // Act
        var exception = await Should.ThrowAsync<FeatureNotSupportedException>(() => session.StartAsync());

        // Assert
        exception.Message.ShouldContain("<WatchiousRuntimeSession>");
        session.State.ShouldBe(RuntimeSessionState.None);
    }

    [Theory]
    [InlineData(RuntimeSessionKind.SmartAlarm, false)]
    [InlineData(RuntimeSessionKind.Mindfulness, true)]
    public async Task StartAsync_WithATimeThatDoesNotFitTheKind_Throws(RuntimeSessionKind kind, bool hasStartAt)
    {
        // Arrange
        var session = CreateSession(kind);

        // Act
        var start = () => session.StartAsync(new RuntimeSessionRequest { StartAt = hasStartAt ? Alarm.StartAt : null });

        // Assert
        await Should.ThrowAsync<ArgumentException>(start);
        session.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task StartAsync_WithATimeThatHasPassed_Throws()
    {
        // Arrange
        var session = CreateSession(RuntimeSessionKind.SmartAlarm);

        // Act
        var start = () => session.StartAsync(new RuntimeSessionRequest { StartAt = Now });

        // Assert
        await Should.ThrowAsync<ArgumentOutOfRangeException>(start);
    }

    [Fact]
    public async Task StartAsync_WhileOneRuns_ThrowsAndKeepsIt()
    {
        // Arrange
        var session = CreateSession(RuntimeSessionKind.Mindfulness);
        await session.StartAsync();

        // Act
        await Should.ThrowAsync<InvalidOperationException>(() => session.StartAsync());

        // Assert
        session.State.ShouldBe(RuntimeSessionState.Running);
        session.Calls.ShouldBe(["start"]);
    }

    [Fact]
    public async Task StartAsync_WhenTheWatchRefuses_LeavesNoSession()
    {
        // Arrange
        var session = CreateSession(RuntimeSessionKind.SmartAlarm);
        session.StartError = new InvalidOperationException("The app isn't on the screen.");

        // Act
        await Should.ThrowAsync<InvalidOperationException>(() => session.StartAsync(Alarm));

        // Assert
        session.State.ShouldBe(RuntimeSessionState.None);
        File.Exists(FilePath).ShouldBeFalse();
    }

    [Fact]
    public async Task Stop_EndsTheSessionOnce()
    {
        // Arrange
        var session = CreateSession(RuntimeSessionKind.PhysicalTherapy);
        var ends = RecordEnds(session);
        await session.StartAsync();

        // Act
        session.Stop();
        session.Stop();
        // The watch confirms it afterwards.
        session.OnEnded(RuntimeSessionEndReason.Stopped);

        // Assert
        ends.ShouldBe([RuntimeSessionEndReason.Stopped]);
        session.Calls.ShouldBe(["start", "stop"]);
        session.State.ShouldBe(RuntimeSessionState.None);
    }

    [Fact]
    public async Task OnExpiring_OfASessionWithoutAnAlarm_OnlyTellsTheApp()
    {
        // Arrange
        var session = CreateSession(RuntimeSessionKind.Mindfulness);
        var expiringCount = 0;
        session.Expiring += (_, _) => expiringCount++;
        await session.StartAsync();

        // Act
        session.OnExpiring();

        // Assert
        expiringCount.ShouldBe(1);
        session.Calls.ShouldBe(["start"]);
        session.State.ShouldBe(RuntimeSessionState.Running);
    }

    [Fact]
    public async Task AnAlarm_IsKnownToTheProcessThatItStarts()
    {
        // Arrange
        await CreateSession(RuntimeSessionKind.SmartAlarm).StartAsync(Alarm);
        _clock.Now = Alarm.StartAt!.Value;

        // Act
        var session = CreateSession(RuntimeSessionKind.SmartAlarm);
        var stateBefore = session.State;
        await session.OnStartedAsync();

        // Assert
        stateBefore.ShouldBe(RuntimeSessionState.Scheduled);
        session.State.ShouldBe(RuntimeSessionState.Running);
        session.Rung.ShouldBe(Alarm);
    }

    [Fact]
    public async Task AnAlarmThatRings_IsStillKnownAfterACrash()
    {
        // Arrange
        var crashed = CreateSession(RuntimeSessionKind.SmartAlarm);
        await crashed.StartAsync(Alarm);
        _clock.Now = Alarm.StartAt!.Value;
        await crashed.OnStartedAsync();

        // Act
        var session = CreateSession(RuntimeSessionKind.SmartAlarm);
        await session.OnStartedAsync();

        // Assert
        session.Rung.ShouldBe(Alarm);
    }

    [Fact]
    public async Task AnAlarmThatEnded_IsForgotten()
    {
        // Arrange
        var ended = CreateSession(RuntimeSessionKind.SmartAlarm);
        await ended.StartAsync(Alarm);
        _clock.Now = Alarm.StartAt!.Value;
        await ended.OnStartedAsync();
        ended.OnEnded(RuntimeSessionEndReason.Stopped);

        // Act
        var session = CreateSession(RuntimeSessionKind.SmartAlarm);

        // Assert
        session.State.ShouldBe(RuntimeSessionState.None);
    }

    [Theory]
    [InlineData(29, RuntimeSessionState.Scheduled)]
    [InlineData(31, RuntimeSessionState.None)]
    public async Task AnAlarmMissedWhileTheWatchWasOff_IsDroppedAfterItsHalfHour(int minutesLate, RuntimeSessionState expected)
    {
        // Arrange
        await CreateSession(RuntimeSessionKind.SmartAlarm).StartAsync(Alarm);

        // Act
        _clock.Now = Alarm.StartAt!.Value.AddMinutes(minutesLate);
        var session = CreateSession(RuntimeSessionKind.SmartAlarm);

        // Assert
        session.State.ShouldBe(expected);
    }

    [Fact]
    public async Task AnAlarmOfAnEarlierVersion_DoesNotBlockAnotherKindOfSession()
    {
        // Arrange
        await CreateSession(RuntimeSessionKind.SmartAlarm).StartAsync(Alarm);
        var session = CreateSession(RuntimeSessionKind.Mindfulness);

        // Act
        await session.StartAsync();

        // Assert
        session.State.ShouldBe(RuntimeSessionState.Running);
    }

    [Fact]
    public async Task OnEnded_OfAnAlarmTheWatchForgot_TellsTheApp()
    {
        // Arrange
        await CreateSession(RuntimeSessionKind.SmartAlarm).StartAsync(Alarm);
        var session = CreateSession(RuntimeSessionKind.SmartAlarm);
        var ends = RecordEnds(session);

        // Act
        session.OnEnded(RuntimeSessionEndReason.Failed);

        // Assert
        ends.ShouldBe([RuntimeSessionEndReason.Failed]);
        session.State.ShouldBe(RuntimeSessionState.None);
    }

    [Fact]
    public async Task OnStartedAsync_OfAnAlarmTheAppDoesNotKnow_StopsItSilently()
    {
        // Arrange
        var session = CreateSession(RuntimeSessionKind.SmartAlarm);

        // Act
        await session.OnStartedAsync();

        // Assert
        session.Calls.ShouldBe(["stop"]);
        session.State.ShouldBe(RuntimeSessionState.None);
    }

    [Fact]
    public async Task OnStartedAsync_LongBeforeItsTime_StopsItSilently()
    {
        // Arrange
        var session = CreateSession(RuntimeSessionKind.SmartAlarm);
        await session.StartAsync(Alarm);

        // Act
        await session.OnStartedAsync();

        // Assert
        session.Calls.ShouldBe(["start", "stop"]);
    }

    [Fact]
    public async Task OnStartedAsync_TwiceForOneAlarm_RingsOnce()
    {
        // Arrange
        var session = await StartDueAlarmAsync(handler: null);

        // Act
        await session.OnStartedAsync();
        await session.OnStartedAsync();

        // Assert
        session.Calls.ShouldBe(["start", "ring"]);
    }

    [Fact]
    public async Task OnStartedAsync_WithAHandler_LeavesTheRingingToIt()
    {
        // Arrange
        var session = await StartDueAlarmAsync(_ => Task.CompletedTask);

        // Act
        await session.OnStartedAsync();
        var callsBeforeExpiring = session.Calls.ToArray();
        session.OnExpiring();

        // Assert
        callsBeforeExpiring.ShouldBe(["start"]);
        // The app found no moment to ring in time.
        session.Calls.ShouldBe(["start", "ring"]);
    }

    [Fact]
    public async Task OnStartedAsync_WithAHandlerThatRings_DoesNotRingAgainWhenItExpires()
    {
        // Arrange
        var session = await StartDueAlarmAsync(session =>
        {
            session.NotifyUser(HapticFeedback.Failure, TimeSpan.FromSeconds(5));
            return Task.CompletedTask;
        });

        // Act
        await session.OnStartedAsync();
        session.OnExpiring();

        // Assert
        session.Calls.ShouldBe(["start", "ring"]);
        session.RepeatEvery.ShouldBe(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task OnStartedAsync_WithAHandlerThatThrows_RingsAndReportsIt()
    {
        // Arrange
        var session = await StartDueAlarmAsync(_ => throw new InvalidOperationException("No accelerometer."));

        // Act
        await session.OnStartedAsync();

        // Assert
        session.Calls.ShouldBe(["start", "ring"]);
        _errors.ShouldBe(["IRuntimeSessionHandler.OnStartedAsync: No accelerometer."]);
    }

    [Fact]
    public async Task OnStartedAsync_WithAHandlerThatStopsTheAlarm_StaysSilent()
    {
        // Arrange
        var session = await StartDueAlarmAsync(session =>
        {
            session.Stop();
            return Task.CompletedTask;
        });

        // Act
        await session.OnStartedAsync();
        session.OnExpiring();

        // Assert
        session.Calls.ShouldBe(["start", "stop"]);
        session.State.ShouldBe(RuntimeSessionState.None);
    }

    [Fact]
    public async Task NotifyUser_BeforeTheAlarmStarts_Throws()
    {
        // Arrange
        var session = CreateSession(RuntimeSessionKind.SmartAlarm);
        await session.StartAsync(Alarm);

        // Act
        var notify = () => session.NotifyUser();

        // Assert
        Should.Throw<InvalidOperationException>(notify);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(61)]
    public async Task NotifyUser_WithARepeatTheWatchDoesNotTake_Throws(int seconds)
    {
        // Arrange
        var session = await StartDueAlarmAsync(_ => Task.CompletedTask);
        await session.OnStartedAsync();

        // Act
        var notify = () => session.NotifyUser(repeatEvery: TimeSpan.FromSeconds(seconds));

        // Assert
        Should.Throw<ArgumentOutOfRangeException>(notify);
    }

    private static List<RuntimeSessionEndReason> RecordEnds(RuntimeSession session)
    {
        var ends = new List<RuntimeSessionEndReason>();
        session.Ended += (_, args) => ends.Add(args.Reason);
        return ends;
    }

    private async Task<TestSession> StartDueAlarmAsync(Func<IRuntimeSession, Task>? handler)
    {
        var session = CreateSession(RuntimeSessionKind.SmartAlarm, handler);
        await session.StartAsync(Alarm);
        _clock.Now = Alarm.StartAt!.Value;
        return session;
    }

    private TestSession CreateSession(RuntimeSessionKind? kind, Func<IRuntimeSession, Task>? handler = null)
    {
        var services = new ServiceCollection();
        if (handler is not null)
        {
            services.AddSingleton<IRuntimeSessionHandler>(new Handler(handler));
        }

        var events = new WatchEvents((eventName, exception) => _errors.Add($"{eventName}: {exception.Message}"));
        return new TestSession(services.BuildServiceProvider(), events, FilePath, _clock, kind);
    }

    private sealed class TestSession(IServiceProvider services, WatchEvents events, string path, TimeProvider time, RuntimeSessionKind? kind)
        : RuntimeSession(services, events, path, time)
    {
        public List<string> Calls { get; } = [];

        public Exception? StartError { get; set; }

        public RuntimeSessionRequest? Rung { get; private set; }

        public TimeSpan RepeatEvery { get; private set; }

        public override RuntimeSessionKind? Kind => kind;

        protected override Task StartPlatformAsync(RuntimeSessionRequest request)
        {
            Calls.Add("start");
            return StartError is null ? Task.CompletedTask : Task.FromException(StartError);
        }

        protected override void StopPlatform()
        {
            Calls.Add("stop");
        }

        protected override void RingPlatform(RuntimeSessionRequest request, HapticFeedback haptic, TimeSpan repeatEvery)
        {
            Calls.Add("ring");
            Rung = request;
            RepeatEvery = repeatEvery;
        }
    }

    private sealed class Handler(Func<IRuntimeSession, Task> handle) : IRuntimeSessionHandler
    {
        public Task OnStartedAsync(IRuntimeSession session)
        {
            return handle(session);
        }
    }

    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }
}
