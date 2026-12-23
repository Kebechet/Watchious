using Watchious.Hosting;

namespace Watchious.Core.Tests;

public sealed class RecordingErrorHandler : IWatchiousErrorHandler
{
    public List<Exception> Exceptions { get; } = [];

    public void OnUnhandledException(Exception exception)
    {
        Exceptions.Add(exception);
    }
}
