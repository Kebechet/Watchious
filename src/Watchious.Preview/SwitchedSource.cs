namespace Watchious.Preview;

// Readings that go on until this is disposed, and start anew when the page switches between the watch's own values and simulated ones.
internal sealed class SwitchedSource : IDisposable
{
    private readonly PreviewWatch _watch;
    private readonly Func<IDisposable?> _start;
    private readonly Lock _lock = new();
    private IDisposable? _source;
    private bool _isStopped;

    // Start gives null when there is nothing to read.
    public SwitchedSource(PreviewWatch watch, Func<IDisposable?> start)
    {
        _watch = watch;
        _start = start;
        lock (_lock)
        {
            watch.SettingsChanged += OnSettingsChanged;
            _source = start();
        }
    }

    public void Dispose()
    {
        _watch.SettingsChanged -= OnSettingsChanged;
        lock (_lock)
        {
            _isStopped = true;
            _source?.Dispose();
        }
    }

    private void OnSettingsChanged(PreviewSettings previous)
    {
        if (previous.IsSimulated == _watch.Settings.IsSimulated)
        {
            return;
        }

        lock (_lock)
        {
            if (_isStopped)
            {
                return;
            }

            _source?.Dispose();
            _source = _start();
        }
    }
}
