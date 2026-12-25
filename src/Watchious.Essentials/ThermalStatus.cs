namespace Watchious.Essentials;

internal abstract class ThermalStatus : IThermalStatus, IDisposable
{
    private readonly WatchedEvent<ThermalState, ThermalStateChangedEventArgs> _stateChanged;

    protected ThermalStatus(WatchEvents events)
    {
        _stateChanged = new(events, this, nameof(StateChanged), () => State, state => new ThermalStateChangedEventArgs(state), Start, Stop);
    }

    public event EventHandler<ThermalStateChangedEventArgs>? StateChanged
    {
        add => _stateChanged.Add(value);
        remove => _stateChanged.Remove(value);
    }

    public abstract ThermalState State { get; }

    public virtual void Dispose()
    {
        _stateChanged.Dispose();
    }

    protected void CheckState()
    {
        _stateChanged.Check();
    }

    protected abstract void Start();

    protected abstract void Stop();
}
