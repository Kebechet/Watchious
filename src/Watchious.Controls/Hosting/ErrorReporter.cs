using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Watchious.Hosting;

// Every exception the app didn't catch passes here once: from an ErrorBoundary, the renderer, a host or the start-up.
internal sealed class ErrorReporter(IServiceProvider services, ILogger<WatchiousApp> logger)
{
    public void Report(Exception exception)
    {
        logger.LogError(exception, "Unhandled exception");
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
