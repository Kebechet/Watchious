namespace Watchious.Hosting;

// Receives every exception the app didn't catch itself, such as for a crash reporter:
//     builder.Services.AddSingleton<IWatchiousErrorHandler, CrashReporter>();
// Watchious logs the exception and shows it to the user either way. Called on the thread the exception came from. When that
// is a thread of the app's own, the process ends as soon as the handler returns.
public interface IWatchiousErrorHandler
{
    void OnUnhandledException(Exception exception);
}
