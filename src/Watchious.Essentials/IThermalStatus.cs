namespace Watchious.Essentials;

// How warm the watch is (MAUI has no such API). A hot watch slows its apps down, and turns itself off when it gets too hot, so an app
// that works hard, such as one that records a workout with a map, does less from Serious on.
public interface IThermalStatus
{
    ThermalState State { get; }

    // Raised on the platform's thread; a page updates itself through InvokeAsync.
    event EventHandler<ThermalStateChangedEventArgs>? StateChanged;
}

public enum ThermalState
{
    Nominal,
    Fair,
    Serious,
    Critical,
}

public sealed class ThermalStateChangedEventArgs(ThermalState state) : EventArgs
{
    public ThermalState State { get; } = state;
}
