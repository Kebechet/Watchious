using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Watchious.Hosting;

// Every exception the app didn't catch passes here once: from an ErrorBoundary, a handler of a watch API's event, the
// renderer, a host, the start-up or a thread that the app started.
internal sealed class ErrorReporter : IDisposable
{
    private readonly IServiceProvider _services;
    private readonly PlatformBuild _build;
    private readonly ILogger<WatchiousApp> _logger;
    private Exception? _lastOfProcess;

    public ErrorReporter(IServiceProvider services, PlatformBuild build, ILogger<WatchiousApp> logger)
    {
        _services = services;
        _build = build;
        _logger = logger;
        AppDomain.CurrentDomain.UnhandledException += OnProcessEnds;
    }

    // Set once the app starts.
    public IWatchiousHost? Host { get; set; }

    public InspectorHost? Inspector { get; set; }

    public void Dispose()
    {
        AppDomain.CurrentDomain.UnhandledException -= OnProcessEnds;
    }

    // The page shows it itself.
    public void ReportFromBoundary(Exception exception)
    {
        _logger.LogError(exception, "Unhandled exception");
        CallHandlers(exception);
    }

    public void ReportUnhandled(Exception exception)
    {
        _logger.LogError(exception, "Unhandled exception");
        CallHandlers(exception);
        Host?.ReportError(exception);
    }

    // The app runs on as if nothing happened, so a user has nothing to be told, unlike a developer.
    public void ReportFromEventHandler(string eventName, Exception exception)
    {
        _logger.LogError(exception, "A handler of {EventName} threw.", eventName);
        CallHandlers(exception);
        if (_build.IsDebug)
        {
            Host?.ReportError(exception);
        }
    }

    // The process ends right after this, so there is no screen left to show the error on.
    private void OnProcessEnds(object sender, UnhandledExceptionEventArgs args)
    {
        var exception = args.ExceptionObject as Exception;
        // Wear OS raises the event twice (WearOSCrashes).
        var isReported = ReferenceEquals(Interlocked.Exchange(ref _lastOfProcess, exception), exception);
        if (exception is null || isReported)
        {
            return;
        }

        _logger.LogCritical(exception, "An unhandled exception ends the app.");
        CallHandlers(exception);
    }

    private void CallHandlers(Exception exception)
    {
        Inspector?.ReportUncaught(exception);
        foreach (var handler in FindHandlers())
        {
            try
            {
                handler.OnUnhandledException(exception);
            }
            catch (Exception handlerException)
            {
                _logger.LogError(handlerException, "The error handler {Handler} threw.", handler.GetType());
            }
        }
    }

    // Looked up here rather than injected, so that a handler that can't be created doesn't hide the exception it is for.
    private IWatchiousErrorHandler[] FindHandlers()
    {
        try
        {
            return [.. _services.GetServices<IWatchiousErrorHandler>()];
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "An error handler couldn't be created.");
            return [];
        }
    }
}
