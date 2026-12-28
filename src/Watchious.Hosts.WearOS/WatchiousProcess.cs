using Android.App;
using Android.Content.PM;
using Android.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;
using Watchious.Hosting;
using Watchious.Hosts.WearOS.Essentials;

namespace Watchious.Hosts.WearOS;

/// <summary>The app of this process.</summary>
/// <remarks>
/// It is created when the process starts, whatever Android starts it for (the app's screen, a broadcast receiver, a service, a
/// job), and lives as long as the process: activities come and go, and show it while they last. A receiver or a service gets
/// the app's services here: WatchiousProcess.App.Services.
/// </remarks>
public static class WatchiousProcess
{
    private static readonly WearOSScreen Screen = new();
    private static readonly WearOSPermissions Permissions = new(Screen);

    private static WatchiousApp? _app;
    private static Exception? _creationError;
    private static ComposeWatchiousHost? _host;

    /// <summary>The app.</summary>
    /// <exception cref="InvalidOperationException">There is none.</exception>
    public static WatchiousApp App => _app ?? throw NoApp();

    // Null when the app registered an IRuntimeSession of its own.
    internal static WearOSRuntimeSession? Session => _app?.Services.GetRequiredService<IRuntimeSession>() as WearOSRuntimeSession;

    internal static WearOSBackgroundLocation? BackgroundLocation => _app?.Services.GetRequiredService<WearOSBackgroundLocation>();

    internal static WearOSBackgroundRecording? BackgroundRecording => _app?.Services.GetRequiredService<WearOSBackgroundRecording>();

    internal static NotificationOptions? NotificationOptions => _app?.Services.GetRequiredService<NotificationOptions>();

    internal static WatchiousTexts Texts => _app?.Services.GetRequiredService<WatchiousTexts>() ?? new WatchiousTexts();

    // From WatchiousAppProvider.
    internal static void CreateApp(Func<WatchiousApp> createWatchiousApp)
    {
        WearOSLanguage.Start(Application.Context, OnLanguageChanged);
        try
        {
            using (WatchiousPlatform.ConfigureServices(services => WearOSEssentials.AddTo(services, Screen, Permissions)))
            {
                _app = createWatchiousApp();
            }
        }
        catch (Exception exception)
        {
            // There is no app, and so none of its log providers and error handlers. The activity shows the error.
            _creationError = exception;
            new LogcatLoggerProvider().CreateLogger(typeof(WatchiousApp).FullName!).LogCritical(exception, "The app couldn't be created.");
            return;
        }

        _app.Services.GetRequiredService<WearOSCrashes>().Start();
        _app.Services.GetRequiredService<WearOSAmbientMode>().StartIfAlwaysOn(Application.Context);
        _ = ReportFailureAsync(_app.StartServicesAsync(), _app);
        _ = ReportFailureAsync(Task.Run(RestoreNotifications), _app);
        _ = ReportFailureAsync(Task.Run(() => Session?.RestoreAlarmAsync() ?? Task.CompletedTask), _app);
    }

    // Main thread, as Hide. A second activity takes the app over from the one it covers, which gets it back when it is
    // started again.
    internal static void Show(Activity activity, ComposeWatchiousHost host, Uri? inspectorUrl)
    {
        if (_host == host)
        {
            return;
        }

        _host?.Detach();
        _host = host;
        Screen.SetActivity(activity);
        if (_app is null)
        {
            host.ReportError(NoApp());
            return;
        }

        _app.InspectorUrl = inspectorUrl;
        _ = ReportFailureAsync(host.StartAsync(_app), _app);
    }

    // The activity is destroyed. Its pages are disposed first: they may still use its screen.
    internal static void Hide(ComposeWatchiousHost host)
    {
        if (_host != host)
        {
            return;
        }

        if (_app is not null)
        {
            _ = ReportFailureAsync(_app.DetachAsync(host), _app);
        }

        _host = null;
        Screen.SetActivity(null);
    }

    // In a process that has shown the app already, the app has its pages.
    internal static void RestoreState(string? state)
    {
        if (_app is not null && state is not null)
        {
            _app.RestoreState(state);
        }
    }

    // Null for an activity that another one took the app from.
    internal static string? SaveState(ComposeWatchiousHost host)
    {
        return _host == host ? _app?.SaveState() : null;
    }

    internal static void OpenRoute(string routeOrLink)
    {
        if (_app is not null)
        {
            _ = ReportFailureAsync(_app.OpenRouteAsync(routeOrLink), _app);
        }
    }

    // A tap clears its notification itself, unlike an action. Cleared before the app's handlers run, as they may show it
    // again. They run on a thread pool thread, since the main thread belongs to the screen.
    internal static async Task HandleNotificationAsync(NotificationResponse response)
    {
        WearOSNotificationContent.Cancel(Application.Context, response.Id);
        if (_app is null)
        {
            return;
        }

        var app = _app;
        await ReportFailureAsync(Task.Run(async () =>
        {
            await app.StartServicesAsync();
            await app.Services.GetRequiredService<NotificationResponses>().HandleAsync(response);
        }), app);
    }

    // On a thread pool thread, since Android starts a job on the main thread.
    internal static async Task RunBackgroundTaskAsync(string id, CancellationToken cancellationToken)
    {
        if (_app is null)
        {
            return;
        }

        var app = _app;
        await ReportFailureAsync(Task.Run(async () =>
        {
            var isKnown = await app.RunBackgroundTaskAsync(id, cancellationToken);
            if (!isKnown)
            {
                app.Services.GetRequiredService<IBackgroundTasks>().Cancel(id);
            }
        }, CancellationToken.None), app);
    }

    internal static void StartAlarm(WearOSRuntimeSession session)
    {
        if (_app is null)
        {
            return;
        }

        var app = _app;
        _ = ReportFailureAsync(Task.Run(async () =>
        {
            await app.StartServicesAsync();
            await session.OnStartedAsync();
        }), app);
    }

    // Returns false when the transfer has to come again.
    internal static async Task<bool> RunBackgroundTransferAsync(BackgroundTransferRequest request, Android.Net.Network? network, CancellationToken cancellationToken)
    {
        if (_app is null)
        {
            return false;
        }

        var app = _app;
        var isDone = true;
        await ReportFailureAsync(Task.Run(async () =>
        {
            var result = await app.Services.GetRequiredService<WearOSBackgroundTransfers>().RunAsync(request, network, cancellationToken);
            if (result is null)
            {
                isDone = false;
                return;
            }

            await app.StartServicesAsync();
            await app.Services.GetRequiredService<BackgroundTransferResults>().HandleAsync(result, cancellationToken);
        }, CancellationToken.None), app);
        return isDone;
    }

    // Whether the answer was to a request of Watchious's own services.
    internal static void OnActivityStopped(Activity activity)
    {
        if (Screen.Activity == activity)
        {
            Permissions.OnActivityStopped();
        }
    }

    internal static bool OnRequestPermissionsResult(int requestCode, Permission[] grantResults)
    {
        return Permissions.OnRequestPermissionsResult(requestCode, grantResults);
    }

    internal static bool OnActivityResult(int requestCode, Result resultCode, Android.Content.Intent? data)
    {
        if (Permissions.OnActivityResult(requestCode))
        {
            return true;
        }

        var speech = _app?.Services.GetRequiredService<ISpeechToText>() as WearOSSpeechToText;
        return speech is not null && speech.OnActivityResult(requestCode, resultCode, data);
    }

    // Whether the app has used it. False when the app registered an IHardwareButtons of its own.
    internal static bool OnKey(KeyEvent key)
    {
        var buttons = _app?.Services.GetRequiredService<IHardwareButtons>() as WearOSHardwareButtons;
        return buttons is not null && buttons.OnKey(key);
    }

    internal static void CallExtensions(Action<IWatchiousActivityExtension> call)
    {
        if (_app is null)
        {
            return;
        }

        foreach (var extension in _app.Services.GetServices<IWatchiousActivityExtension>())
        {
            try
            {
                call(extension);
            }
            catch (Exception exception)
            {
                _app.ReportError(exception);
            }
        }
    }

    // The texts of the notifications' actions and channels. The activity creates the pages again itself.
    private static void OnLanguageChanged()
    {
        if (_app is null)
        {
            return;
        }

        _ = ReportFailureAsync(Task.Run(() =>
        {
            NotificationOptions!.Reload();
            WearOSNotificationContent.CreateChannels(Application.Context, NotificationOptions);
        }), _app);
    }

    private static void RestoreNotifications()
    {
        WearOSNotificationContent.CreateChannels(Application.Context, NotificationOptions!);
        WearOSNotificationAlarms.RestoreAll();
    }

    private static InvalidOperationException NoApp()
    {
        return _creationError is null
            ? new InvalidOperationException("This process has no Watchious app: only the app's main process creates one.")
            : new InvalidOperationException("The app couldn't be created.", _creationError);
    }

    private static async Task ReportFailureAsync(Task task, WatchiousApp app)
    {
        try
        {
            await task;
        }
        catch (Exception exception)
        {
            app.ReportError(exception);
        }
    }
}
