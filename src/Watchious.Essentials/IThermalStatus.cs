namespace Watchious.Essentials;

/// <summary>How warm the watch is (MAUI has no such API).</summary>
/// <remarks>
/// A hot watch slows its apps down, and turns itself off when it gets too hot, so an app that works hard, such as one that
/// records a workout with a map, does less from Serious on.
/// </remarks>
public interface IThermalStatus
{
    /// <summary>How warm the watch is now.</summary>
    ThermalState State { get; }

    /// <summary>
    /// The watch got warmer or cooler. Raised on the platform's thread; a page updates itself through InvokeAsync.
    /// </summary>
    event EventHandler<ThermalStateChangedEventArgs>? StateChanged;
}

/// <summary>How warm the watch is.</summary>
public enum ThermalState
{
    /// <summary>As usual.</summary>
    Nominal,

    /// <summary>A little warm. The app can still do its work.</summary>
    Fair,

    /// <summary>Hot: the watch slows its apps down, so the app should do less.</summary>
    Serious,

    /// <summary>Too hot: the app should stop all it can.</summary>
    Critical,
}

/// <summary>What IThermalStatus.StateChanged tells.</summary>
/// <param name="state">How warm the watch is now.</param>
public sealed class ThermalStateChangedEventArgs(ThermalState state) : EventArgs
{
    /// <summary>How warm the watch is now.</summary>
    public ThermalState State { get; } = state;
}
