using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Hosting;
using Watchious.Hosts.watchOS.Essentials;

namespace Watchious.Hosts.watchOS;

/// <summary>What the Swift host calls in the app.</summary>
/// <remarks>
/// Called from the [UnmanagedCallersOnly] exports of the app project. NativeAOT only exports entry points from the app's own
/// assembly, so the exports live there and forward here.
/// </remarks>
public static unsafe class WatchOSBridge
{
    /// <summary>The call did what it should.</summary>
    public const int Success = 0;

    /// <summary>Start was called a second time.</summary>
    public const int AlreadyStarted = 1;

    /// <summary>There is no app yet.</summary>
    public const int NotStarted = 2;

    /// <summary>A value is missing.</summary>
    public const int InvalidArgument = 3;

    /// <summary>The app couldn't be created. The host shows the error.</summary>
    public const int StartFailed = 4;

    private static WatchiousApp? _app;
    private static NativeWatchiousHost? _host;

    /// <summary>Creates the app and shows it.</summary>
    /// <param name="createApp">Creates the app.</param>
    /// <param name="addServices">Adds services of the app project's own, before the app's.</param>
    /// <param name="applyPatches">Shows a render batch: its bytes and their number.</param>
    /// <param name="reportError">Shows an error: a UTF-8 text and its length.</param>
    /// <returns>Success, or why it didn't start.</returns>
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

    /// <summary>The user did something with a control, or a native view raised an event.</summary>
    /// <param name="eventHandlerId">The number that the host got with the event.</param>
    /// <param name="eventNameUtf8">The event's name.</param>
    /// <param name="valueUtf8">What the control sends with it, or null.</param>
    /// <returns>Success, or why the event was dropped.</returns>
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

    /// <summary>Something outside the app asks for a page.</summary>
    /// <param name="routeOrLinkUtf8">A route, or a link to one.</param>
    public static void OpenRoute(byte* routeOrLinkUtf8)
    {
        var routeOrLink = Marshal.PtrToStringUTF8((nint)routeOrLinkUtf8);
        if (_app is not null && routeOrLink is not null)
        {
            ReportFailure(_app.OpenRouteAsync(routeOrLink), _app);
        }
    }

    /// <summary>The oldest batch that the host has is on the display now.</summary>
    public static void PatchesApplied()
    {
        _host?.OnPatchesApplied();
    }

    /// <summary>The host couldn't apply the oldest batch that it has.</summary>
    /// <param name="errorUtf8">Why.</param>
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
