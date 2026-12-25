namespace Watchious.Essentials;

internal abstract class Vibration : IVibration
{
    private static readonly TimeSpan DefaultDuration = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan LongestDuration = TimeSpan.FromSeconds(5);

    public abstract bool IsSupported { get; }

    public void Vibrate()
    {
        Vibrate(DefaultDuration);
    }

    public void Vibrate(TimeSpan duration)
    {
        ThrowIfNotSupported();
        if (duration < TimeSpan.FromMilliseconds(1))
        {
            return;
        }

        VibratePlatform(duration < LongestDuration ? duration : LongestDuration);
    }

    public void Cancel()
    {
        ThrowIfNotSupported();
        CancelPlatform();
    }

    protected abstract void VibratePlatform(TimeSpan duration);

    protected abstract void CancelPlatform();

    private void ThrowIfNotSupported()
    {
        if (!IsSupported)
        {
            throw new FeatureNotSupportedException("This watch has no vibration of a set length. An Apple Watch plays haptics only: IHaptics.");
        }
    }
}
