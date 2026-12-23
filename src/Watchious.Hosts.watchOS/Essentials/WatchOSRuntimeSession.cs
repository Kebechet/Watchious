using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.Hosts.watchOS.Essentials;

// An extended runtime session (platforms/watchOS/Host/RuntimeSession.swift).
internal sealed class WatchOSRuntimeSession(IServiceProvider services, WatchEvents events)
    : RuntimeSession(services, events, FilePath)
{
    // What the host reports: how a session ended, or ErrorBase and the code of its error.
    private const int Success = 0;
    private const int SessionInProgress = 1;
    private const int Expired = 2;
    private const int ResignedFrontmost = 3;
    private const int SuppressedBySystem = 4;
    private const int ErrorBase = 100;
    private const int ScheduledTooFarInAdvance = ErrorBase + 2;
    private const int MustBeActive = ErrorBase + 3;
    private const int ExceededResourceLimits = ErrorBase + 5;
    private const int BackgroundRefreshDisabled = ErrorBase + 6;

    private const int Started = 1;
    private const int IsExpiring = 2;

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Watchious", "session.json");

    public static WatchiousApp? App { get; set; }

    public override RuntimeSessionKind? Kind { get; } = ReadKind();

    // From the host, on a thread pool thread: a scheduled session may have started the app for it.
    public static async Task OnNativeEventAsync(int sessionEvent, int reason)
    {
        if (App is null)
        {
            return;
        }

        try
        {
            // An app may have registered an IRuntimeSession of its own.
            var session = App.Services.GetRequiredService<IRuntimeSession>() as WatchOSRuntimeSession;
            if (session is null)
            {
                return;
            }

            switch (sessionEvent)
            {
                case Started:
                    await App.StartServicesAsync();
                    await session.OnStartedAsync();
                    break;
                case IsExpiring:
                    session.OnExpiring();
                    break;
                default:
                    session.OnEnded(ToEndReason(reason));
                    break;
            }
        }
        catch (Exception exception)
        {
            App.ReportError(exception);
        }
    }

    protected override async Task StartPlatformAsync(RuntimeSessionRequest request)
    {
        var startAt = request.StartAt is null ? 0 : request.StartAt.Value.ToUnixTimeMilliseconds() / 1000.0;
        var result = await WatchOSCallbacks.RunAsync(token => WatchOSNative.SessionStart(token, startAt));
        if (result != Success)
        {
            throw new InvalidOperationException(result switch
            {
                SessionInProgress => "watchOS still runs another session of the app.",
                SuppressedBySystem => "watchOS doesn't allow a session now.",
                ScheduledTooFarInAdvance => "watchOS takes a session at most 36 hours ahead.",
                MustBeActive => "watchOS starts and schedules a session only while the app is active on the screen.",
                BackgroundRefreshDisabled => "The user has turned off Background App Refresh for the app, which a session needs.",
                _ => $"watchOS didn't start the session ({result}).",
            });
        }
    }

    protected override void StopPlatform()
    {
        WatchOSNative.SessionStop();
    }

    protected override void RingPlatform(RuntimeSessionRequest request, HapticFeedback haptic, TimeSpan repeatEvery)
    {
        WatchOSNative.SessionRing((int)haptic, repeatEvery.TotalSeconds);
        if (App is not null && request.Route is not null)
        {
            _ = App.OpenRouteAsync(request.Route);
        }
    }

    private static RuntimeSessionKind? ReadKind()
    {
        var kind = WatchOSNative.SessionKind();
        return kind < 0 ? null : (RuntimeSessionKind)kind;
    }

    private static RuntimeSessionEndReason ToEndReason(int reason)
    {
        return reason switch
        {
            Success => RuntimeSessionEndReason.Stopped,
            Expired => RuntimeSessionEndReason.Expired,
            ResignedFrontmost => RuntimeSessionEndReason.LeftApp,
            SuppressedBySystem or ExceededResourceLimits => RuntimeSessionEndReason.System,
            _ => RuntimeSessionEndReason.Failed,
        };
    }
}
