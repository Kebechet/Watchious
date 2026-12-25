using System.Globalization;

namespace Watchious.Controls;

// How a control gets from its old look to its new one: SwiftUI's Animation. C# only declares it, and the watch draws every step by itself.
// With the watch's setting for less motion, and on the dimmed screen, the new look is there at once.
//
// <ProgressView Value="@done" Animation="Animation.EaseInOut(2)" />
public sealed record Animation
{
    private readonly string _protocolValue;

    private Animation(string curve, double seconds, params ReadOnlySpan<double> others)
    {
        if (!(seconds > 0) || !double.IsFinite(seconds))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "An animation takes some time. A control without one changes at once.");
        }

        _protocolValue = string.Create(CultureInfo.InvariantCulture, $"{curve} {seconds}");
        foreach (var other in others)
        {
            _protocolValue += string.Create(CultureInfo.InvariantCulture, $" {other}");
        }
    }

    // What the watch uses where none is set, such as for a Transition.
    public static Animation Default { get; } = Spring();

    // As fast at its end as at its start.
    public static Animation Linear(double seconds = 0.35)
    {
        return new Animation(nameof(Linear), seconds);
    }

    // It starts slowly.
    public static Animation EaseIn(double seconds = 0.35)
    {
        return new Animation(nameof(EaseIn), seconds);
    }

    // It ends slowly.
    public static Animation EaseOut(double seconds = 0.35)
    {
        return new Animation(nameof(EaseOut), seconds);
    }

    // It starts and ends slowly.
    public static Animation EaseInOut(double seconds = 0.35)
    {
        return new Animation(nameof(EaseInOut), seconds);
    }

    // It moves quickly at first and gently into its place. With a bounce, from 0 to below 1, it swings past its end before it stays there,
    // which takes longer.
    public static Animation Spring(double seconds = 0.5, double bounce = 0)
    {
        if (!(bounce >= 0 && bounce < 1))
        {
            throw new ArgumentOutOfRangeException(nameof(bounce), bounce, "A spring's bounce is from 0 to below 1. With 1 it would never come to rest.");
        }

        return new Animation(nameof(Spring), seconds, bounce);
    }

    // "EaseInOut 4", "Spring 0.5 0"
    internal string ToProtocol()
    {
        return _protocolValue;
    }
}
