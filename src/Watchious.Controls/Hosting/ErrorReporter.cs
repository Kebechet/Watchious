using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Watchious.Hosting;

// Every exception the app didn't catch passes here once: from an ErrorBoundary, a handler of a watch API's event, the
// renderer, a host or the start-up.
internal sealed class ErrorReporter(IServiceProvider services, PlatformBuild build, ILogger<WatchiousApp> logger)
{
    // Set once the app starts.
    public IWatchiousHost? Host { get; set; }

    // The page shows it itself.
    public void ReportFromBoundary(Exception exception)
    {
        logger.LogError(exception, "Unhandled exception");
        CallHandlers(exception);
    }

    public void ReportUnhandled(Exception exception)
    {
        logger.LogError(exception, "Unhandled exception");
        CallHandlers(exception);
        Host?.ReportError(exception);
    }

    // The app runs on as if nothing happened, so a user has nothing to be told, unlike a developer.
    public void ReportFromEventHandler(string eventName, Exception exception)
    {
        logger.LogError(exception, "A handler of {EventName} threw.", eventName);
        CallHandlers(exception);
        if (build.IsDebug)
        {
            Host?.ReportError(exception);
        }
    }

    private void CallHandlers(Exception exception)
    {
        foreach (var handler in FindHandlers())
        {
            try
            {
                handler.OnUnhandledException(exception);
            }
            catch (Exception handlerException)
            {
                logger.LogError(handlerException, "The error handler {Handler} threw.", handler.GetType());
            }
        }
    }

    // Looked up here rather than injected, so that a handler that can't be created doesn't hide the exception it is for.
    private IWatchiousErrorHandler[] FindHandlers()
    {
        try
        {
            return [.. services.GetServices<IWatchiousErrorHandler>()];
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "An error handler couldn't be created.");
            return [];
        }
    }
}
