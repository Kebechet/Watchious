using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Hosting;
using Watchious.Hosts.watchOS.Essentials;

namespace Watchious.Hosts.watchOS;

// Called from the [UnmanagedCallersOnly] exports of the app project. NativeAOT only exports entry points
// from the app's own assembly, so the exports live there and forward here.
public static unsafe class WatchOSBridge
{
    public const int Success = 0;
    public const int AlreadyStarted = 1;
    public const int NotStarted = 2;
    public const int InvalidArgument = 3;
    public const int StartFailed = 4;

    private static WatchiousApp? _app;
    private static NativeWatchiousHost? _host;

    public static int Start(
        Func<WatchiousApp> createApp,
        Action<IServiceCollection> addServices,
        delegate* unmanaged<byte*, int, void> applyPatches,
        delegate* unmanaged<byte*, int, void> reportError)
    {
        if (_app is not null)
        {
            return AlreadyStarted;
        }

        if (applyPatches is null || reportError is null)
        {
            return InvalidArgument;
        }

        AppLanguages.Use(AppLanguages.Read(WatchOSNative.TakeString(WatchOSNative.AppString(20))));
        var host = new NativeWatchiousHost(applyPatches, reportError);
        WatchiousApp app;
        try
        {
            using (WatchiousPlatform.ConfigureServices(WatchOSEssentials.AddTo + addServices))
            {
                app = createApp();
            }
        }
        catch (Exception exception)
        {
            // There is no app, and so none of its log providers and error handlers.
            new UnifiedLogLoggerProvider().CreateLogger(typeof(WatchiousApp).FullName!).LogCritical(exception, "The app couldn't be created.");
            host.ReportError(exception);
            return StartFailed;
        }

        WatchOSCallbacks.Logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Watchious.Essentials");
        WatchOSNotificationCenter.Start(app);
        WatchOSBackgroundRefresh.App = app;
        WatchOSRuntimeSession.App = app;
        WatchOSTransferResults.Start(app);
        // Launch arguments come only from the developer's tools (simctl, devicectl, Xcode), never from users.
        var inspectorUrl = WatchOSNative.TakeString(WatchOSNative.InspectorUrl());
        if (Uri.TryCreate(inspectorUrl, UriKind.Absolute, out var url))
        {
            app.InspectorUrl = url;
        }

        WatchOSSavedState.Restore(app);
        _app = app;
        _host = host;
        ReportFailure(app.StartAsync(host), app);
        return Success;
    }

    public static int Dispatch(ulong eventHandlerId, byte* eventNameUtf8, byte* valueUtf8)
    {
        if (_app is null)
        {
            return NotStarted;
        }

        var eventName = Marshal.PtrToStringUTF8((nint)eventNameUtf8);
        if (eventName is null)
        {
            return InvalidArgument;
        }

        var value = Marshal.PtrToStringUTF8((nint)valueUtf8);
        ReportFailure(_app.DispatchEventAsync(eventHandlerId, eventName, value), _app);
        return Success;
    }

    public static void OpenRoute(byte* routeOrLinkUtf8)
    {
        var routeOrLink = Marshal.PtrToStringUTF8((nint)routeOrLinkUtf8);
        if (_app is not null && routeOrLink is not null)
        {
            ReportFailure(_app.OpenRouteAsync(routeOrLink), _app);
        }
    }

    public static void PatchesApplied()
    {
        _host?.OnPatchesApplied();
    }

    public static void PatchesFailed(byte* errorUtf8)
    {
        _host?.OnPatchesFailed(Marshal.PtrToStringUTF8((nint)errorUtf8) ?? "");
    }

    private static void ReportFailure(Task task, WatchiousApp app)
    {
        task.ContinueWith(
            failed => app.ReportError(failed.Exception!.GetBaseException()),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }
}
