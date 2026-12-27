using System.Globalization;

namespace Watchious.Controls;

/// <summary>How a control gets from its old look to its new one: SwiftUI's Animation.</summary>
/// <remarks>
/// C# only declares it, and the watch draws every step by itself. With the watch's setting for less motion, and on the dimmed
/// screen, the new look is there at once.
/// <code>
/// &lt;ProgressView Value="@done" Animation="Animation.EaseInOut(2)" /&gt;
/// </code>
/// </remarks>
public sealed record Animation
{
    private readonly string _protocolValue;

    private Animation(string curve, double seconds, params ReadOnlySpan<double> others)
    {
        if (!(seconds > 0) || !double.IsFinite(seconds))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "An animation takes some time. A control without one changes at once.");
        }

        RestSeconds = seconds;
        _protocolValue = string.Create(CultureInfo.InvariantCulture, $"{curve} {seconds}");
        foreach (var other in others)
        {
            _protocolValue += string.Create(CultureInfo.InvariantCulture, $" {other}");
        }
    }

    /// <summary>What the watch uses where none is set, such as for a Transition.</summary>
    public static Animation Default { get; } = Spring();

    /// <summary>As fast at its end as at its start.</summary>
    /// <param name="seconds">How long it takes.</param>
    /// <returns>The animation.</returns>
    public static Animation Linear(double seconds = 0.35)
    {
        return new Animation(nameof(Linear), seconds);
    }

    /// <summary>It starts slowly.</summary>
    /// <param name="seconds">How long it takes.</param>
    /// <returns>The animation.</returns>
    public static Animation EaseIn(double seconds = 0.35)
    {
        return new Animation(nameof(EaseIn), seconds);
    }

    /// <summary>It ends slowly.</summary>
    /// <param name="seconds">How long it takes.</param>
    /// <returns>The animation.</returns>
    public static Animation EaseOut(double seconds = 0.35)
    {
        return new Animation(nameof(EaseOut), seconds);
    }

    /// <summary>It starts and ends slowly.</summary>
    /// <param name="seconds">How long it takes.</param>
    /// <returns>The animation.</returns>
    public static Animation EaseInOut(double seconds = 0.35)
    {
        return new Animation(nameof(EaseInOut), seconds);
    }

    /// <summary>It moves quickly at first and gently into its place.</summary>
    /// <remarks>With a bounce it swings past its end before it stays there, which takes longer.</remarks>
    /// <param name="seconds">How long it takes, without the swinging.</param>
    /// <param name="bounce">From 0 to below 1.</param>
    /// <returns>The animation.</returns>
    public static Animation Spring(double seconds = 0.5, double bounce = 0)
    {
        if (!(bounce >= 0 && bounce < 1))
        {
            throw new ArgumentOutOfRangeException(nameof(bounce), bounce, "A spring's bounce is from 0 to below 1. With 1 it would never come to rest.");
        }

        // It swings around its end, less and less: this is when a hundredth of the way is left.
        return new Animation(nameof(Spring), seconds, bounce) { RestSeconds = seconds * Math.Max(1, 0.73 / (1 - bounce)) };
    }

    // How long it takes until the control rests.
    internal TimeSpan Duration => TimeSpan.FromSeconds(Math.Min(RestSeconds, TimeSpan.SecondsPerDay));

    private double RestSeconds { get; init; }

    // "EaseInOut 4", "Spring 0.5 0"
    internal string ToProtocol()
    {
        return _protocolValue;
    }
}
