namespace Watchious.Hosting;

/// <summary>Receives every exception the app didn't catch itself, such as for a crash reporter.</summary>
/// <remarks>
/// <code>
/// builder.Services.AddSingleton&lt;IWatchiousErrorHandler, CrashReporter&gt;();
/// </code>
/// Watchious logs the exception and shows it to the user either way. Called on the thread the exception came from. When that is
/// a thread of the app's own, the process ends as soon as the handler returns.
/// </remarks>
public interface IWatchiousErrorHandler
{
    /// <summary>Called with each such exception.</summary>
    /// <param name="exception">The exception.</param>
    void OnUnhandledException(Exception exception);
}
