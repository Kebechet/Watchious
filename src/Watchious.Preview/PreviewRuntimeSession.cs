using Microsoft.Extensions.Logging;
using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.Preview;

// The app's session, which lasts as long as on a watch, or a shorter duration to try Expiring and Ended with. The computer
// doesn't pause the app, and an alarm rings in the log.
internal sealed class PreviewRuntimeSession(
    IServiceProvider services,
    WatchEvents events,
    ILoggerFactory loggers,
    PreviewPlatform platform,
    RuntimeSessionKind? kind,
    TimeProvider clock,
    TimeSpan? duration) : RuntimeSession(services, events, path: null, clock), IDisposable
{
    // Expiring comes this long before the end, as in the watchOS simulator.
    private static readonly TimeSpan ExpiryWarning = TimeSpan.FromSeconds(15);

    private readonly ILogger _log = loggers.CreateLogger("Watchious.Preview");
    private CancellationTokenSource _running = new();

    public override RuntimeSessionKind? Kind => kind;

    public void Dispose()
    {
        _running.Cancel();
    }

    protected override Task StartPlatformAsync(RuntimeSessionRequest request)
    {
        _running.Cancel();
        _running = new CancellationTokenSource();
        if (request.StartAt is null)
        {
            _log.LogInformation("Session {Kind}: started", kind);
        }
        else
        {
            _log.LogInformation("Session {Kind}: starts at {StartAt}", kind, request.StartAt.Value.ToLocalTime());
        }

        _ = RunAsync(request, _running.Token);
        return Task.CompletedTask;
    }

    protected override void StopPlatform()
    {
        _running.Cancel();
        _log.LogInformation("Session {Kind}: stopped", kind);
    }

    protected override void RingPlatform(RuntimeSessionRequest request, HapticFeedback haptic, TimeSpan repeatEvery)
    {
        _log.LogInformation("Session {Kind}: rings with {Haptic} every {RepeatEvery} s until it stops", kind, haptic, repeatEvery.TotalSeconds);
    }

    private async Task RunAsync(RuntimeSessionRequest request, CancellationToken token)
    {
        try
        {
            if (request.StartAt is not null)
            {
                await Task.Delay(UntilStart(request.StartAt.Value), Time, token);
                _log.LogInformation("Session {Kind}: started", kind);
                await OnStartedAsync();
            }

            var length = duration ?? DurationOnWatch();
            if (length is null)
            {
                return;
            }

            var warning = ExpiryWarning < length.Value / 2 ? ExpiryWarning : length.Value / 2;
            await Task.Delay(length.Value - warning, Time, token);
            _log.LogInformation("Session {Kind}: ends in {Warning} s", kind, warning.TotalSeconds);
            OnExpiring();
            await Task.Delay(warning, Time, token);
            _log.LogInformation("Session {Kind}: expired", kind);
            OnEnded(RuntimeSessionEndReason.Expired);
        }
        catch (OperationCanceledException)
        {
            // Stopped, or the app has ended.
        }
    }

    private TimeSpan UntilStart(DateTimeOffset startAt)
    {
        var delay = startAt - Time.GetUtcNow();
        return delay > TimeSpan.Zero ? delay : TimeSpan.Zero;
    }

    private TimeSpan? DurationOnWatch()
    {
        if (kind == RuntimeSessionKind.SmartAlarm)
        {
            return AlarmDuration;
        }

        if (platform == PreviewPlatform.WearOS)
        {
            return null;
        }

        return kind == RuntimeSessionKind.SelfCare ? TimeSpan.FromMinutes(10) : TimeSpan.FromHours(1);
    }
}
