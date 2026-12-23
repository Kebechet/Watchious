using Watchious.Hosting;

namespace Watchious.Samples.Counter;

// Where a real app would forward the exception to its crash reporter.
public sealed class ReportedErrors : IWatchiousErrorHandler
{
    private int _count;

    public int Count => _count;

    public void OnUnhandledException(Exception exception)
    {
        Interlocked.Increment(ref _count);
    }
}
