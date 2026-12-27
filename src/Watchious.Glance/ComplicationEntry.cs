using Watchious.Controls;

namespace Watchious.Glance;

/// <summary>What a complication shows from a moment on. Each place on a watch face takes from it what it has room for.</summary>
/// <remarks>
/// <code>
/// new ComplicationEntry("6.2k")
/// {
///     Title = "Steps",
///     LongText = "6,240 of 10,000 steps",
///     Icon = Icon.Walk,
///     Value = 6240,
///     Through = 10000,
///     Route = Routes.Steps(),
/// }
/// </code>
/// </remarks>
/// <param name="Text">The short text, which a small round place shows: up to about seven letters.</param>
public sealed record ComplicationEntry(ComplicationText Text)
{
    /// <summary>From when the complication shows this, until the next entry. Null for now.</summary>
    public DateTimeOffset? Start { get; init; }

    /// <summary>What the text is, such as Steps, where there is room for it.</summary>
    public ComplicationText? Title { get; init; }

    /// <summary>The text for a wide place. Without one it shows the short text.</summary>
    public ComplicationText? LongText { get; init; }

    /// <summary>The value of the ring or the bar, for the types RangedValue and GoalProgress.</summary>
    public double? Value { get; init; }

    /// <summary>The value at which the ring is empty. A GoalProgress always starts at 0.</summary>
    public double From { get; init; }

    /// <summary>The value at which the ring is full. A GoalProgress may go beyond it.</summary>
    public double Through { get; init; } = 1;

    /// <summary>An icon that both watches have.</summary>
    public Icon? Icon { get; init; }

    /// <summary>An SF Symbol for the Apple Watch, in place of the Icon.</summary>
    public string? AppleSymbol { get; init; }

    /// <summary>A Material icon for Wear OS, in place of the Icon.</summary>
    /// <remarks>
    /// A release build keeps only the icons whose names it finds in the code, as in <c>MaterialIcon = "DirectionsWalk"</c>. The project
    /// names the others: <c>&lt;WatchiousMaterialIcon Include="DirectionsWalk" /&gt;</c>.
    /// </remarks>
    public string? MaterialIcon { get; init; }

    /// <summary>One of the app's images, in place of an icon. Watch faces show only its shape, in a color of their own.</summary>
    public string? Image { get; init; }

    /// <summary>What a screen reader says. Without it, it reads the texts.</summary>
    public string? Description { get; init; }

    /// <summary>The page that a tap opens, such as /steps. Without one a tap opens the app.</summary>
    public string? Route { get; init; }

    internal bool HasIcon => Icon is not null || AppleSymbol is not null || MaterialIcon is not null || Image is not null;
}
