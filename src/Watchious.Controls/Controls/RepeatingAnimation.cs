using System.Globalization;

namespace Watchious.Controls;

/// <summary>What a control does again and again until the page takes it away: a heart that beats, a dot that blinks.</summary>
/// <remarks>
/// The watch draws every step by itself, so it needs no work from C#. It costs energy all the time, though, so it is for what is
/// going on right now, such as a recording. It rests on the dimmed screen, while the control isn't shown, and with the watch's
/// setting for less motion. The control's own Scale, Rotation and Opacity count as well.
/// <code>
/// &lt;Image Icon="Icon.Heart" RepeatingAnimation="RepeatingAnimation.Pulse(seconds: 60.0 / beatsPerMinute)" /&gt;
/// </code>
/// </remarks>
public sealed record RepeatingAnimation
{
    private readonly string _protocolValue;

    private RepeatingAnimation(string kind, double seconds, double? amount = null)
    {
        if (!(seconds > 0) || !double.IsFinite(seconds))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "A repeating animation takes some time for each round.");
        }

        _protocolValue = string.Create(CultureInfo.InvariantCulture, $"{kind} {seconds}");
        if (amount is not null)
        {
            _protocolValue += string.Create(CultureInfo.InvariantCulture, $" {amount.Value}");
        }
    }

    /// <summary>The control grows and shrinks back, or the other way round with a scale below 1.</summary>
    /// <param name="scale">How large it gets: 1.2 is a fifth larger.</param>
    /// <param name="seconds">How long it takes to get there and back. Another value counts from the next beat on.</param>
    /// <returns>The animation.</returns>
    public static RepeatingAnimation Pulse(double scale = 1.2, double seconds = 1)
    {
        if (!(scale >= 0) || !double.IsFinite(scale))
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "A control can't be smaller than nothing.");
        }

        return new RepeatingAnimation(nameof(Pulse), seconds, scale);
    }

    /// <summary>The control fades and comes back.</summary>
    /// <param name="opacity">How much of it is left: from 0 to 1.</param>
    /// <param name="seconds">How long it takes to fade and come back.</param>
    /// <returns>The animation.</returns>
    public static RepeatingAnimation Fade(double opacity = 0.3, double seconds = 1.5)
    {
        if (!(opacity >= 0 && opacity <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(opacity), opacity, "An opacity is from 0 to 1.");
        }

        return new RepeatingAnimation(nameof(Fade), seconds, opacity);
    }

    /// <summary>The control turns clockwise around its middle, always as fast.</summary>
    /// <param name="seconds">How long a whole turn takes.</param>
    /// <returns>The animation.</returns>
    public static RepeatingAnimation Spin(double seconds = 2)
    {
        return new RepeatingAnimation(nameof(Spin), seconds);
    }

    // "Pulse 1 1.2", "Spin 2"
    internal string ToProtocol()
    {
        return _protocolValue;
    }
}
