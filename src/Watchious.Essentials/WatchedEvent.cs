namespace Watchious.Essentials;

// The event of a value that the platform watches only while the event has a handler. Raised only when the value has really changed:
// Android sends its battery broadcast for each change of the temperature too.
internal sealed class WatchedEvent<TValue, TEventArgs>(
    WatchEvents events,
    object sender,
    string name,
    Func<TValue> read,
    Func<TValue, TEventArgs> toEventArgs,
    Action start,
    Action stop) : IDisposable
{
    private readonly Lock _lock = new();
    private EventHandler<TEventArgs>? _handlers;
    private TValue? _lastValue;

    public void Add(EventHandler<TEventArgs>? handler)
    {
        // Not under the lock, here and below: reading may wait for the main thread, which may wait for the lock.
        var value = read();
        lock (_lock)
        {
            var isFirst = _handlers is null;
            _handlers += handler;
            if (isFirst && _handlers is not null)
            {
                _lastValue = value;
                start();
            }
        }
    }

    public void Remove(EventHandler<TEventArgs>? handler)
    {
        lock (_lock)
        {
            if (_handlers is null)
            {
                return;
            }

            _handlers -= handler;
            if (_handlers is null)
            {
                stop();
            }
        }
    }

    // For the platform's word that the value may have changed, on any thread.
    public void Check()
    {
        var value = read();
        EventHandler<TEventArgs>? handlers;
        lock (_lock)
        {
            if (_handlers is null || EqualityComparer<TValue>.Default.Equals(value, _lastValue))
            {
                return;
            }

            _lastValue = value;
            handlers = _handlers;
        }

        events.Raise(handlers, sender, toEventArgs(value), name);
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_handlers is not null)
            {
                _handlers = null;
                stop();
            }
        }
    }
}
