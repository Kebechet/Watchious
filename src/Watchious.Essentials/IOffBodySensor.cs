namespace Watchious.Essentials;

// Whether the watch is on the wrist, on Wear OS. An Apple Watch doesn't tell its apps, so IsSupported is false there.
public interface IOffBodySensor
{
    bool IsSupported { get; }

    bool IsMonitoring { get; }

    // ReadingChanged then says whether the watch is worn, and again after each change.
    void Start();

    void Stop();

    // Raised on the platform's thread; a page updates itself through InvokeAsync.
    event EventHandler<OffBodyChangedEventArgs>? ReadingChanged;
}

public readonly record struct OffBodyData(bool IsWorn);

public sealed class OffBodyChangedEventArgs(OffBodyData reading) : EventArgs
{
    public OffBodyData Reading { get; } = reading;
}
