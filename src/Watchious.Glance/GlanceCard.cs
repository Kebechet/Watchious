namespace Watchious.Glance;

/// <summary>What a card shows from a moment on: as a Tile on Wear OS, and in the Smart Stack of an Apple Watch.</summary>
/// <remarks>
/// Under its title a card shows a text, a value with its ring, or up to three rows:
/// <code>
/// new GlanceCard("Steps")
/// {
///     Icon = Icon.Walk,
///     Value = 6240,
///     Through = 10000,
///     ValueText = "6,240",
///     Body = "of 10,000",
///     Buttons = [new GlanceButton("Start a walk", Routes.Walk()) { Icon = Icon.Play }],
///     Route = Routes.Steps(),
/// }
/// </code>
/// </remarks>
/// <param name="Title">What the card is about, in a word or two.</param>
public sealed record GlanceCard(GlanceText Title) : GlanceElement
{
    /// <summary>From when the card shows this, until the next one. Null for now.</summary>
    public DateTimeOffset? Start { get; init; }

    /// <summary>The text of the card, or beside the ring of its Value.</summary>
    public GlanceText? Body { get; init; }

    /// <summary>The value of a ring. Without one the card has no ring.</summary>
    public double? Value { get; init; }

    /// <summary>The value at which the ring is empty.</summary>
    public double From { get; init; }

    /// <summary>The value at which the ring is full.</summary>
    public double Through { get; init; } = 1;

    /// <summary>The value as a text, beside the ring.</summary>
    public GlanceText? ValueText { get; init; }

    /// <summary>Up to three rows, in place of the Body and the Value.</summary>
    public IReadOnlyList<GlanceRow> Rows { get; init; } = [];

    /// <summary>Up to two buttons, each of which opens a page.</summary>
    public IReadOnlyList<GlanceButton> Buttons { get; init; } = [];

    /// <summary>What a screen reader says for the card without its buttons. Without it, it reads the texts.</summary>
    public string? Description { get; init; }

    /// <summary>The page that a tap beside the buttons opens, such as /steps. Without one a tap opens the app.</summary>
    public string? Route { get; init; }

    /// <summary>When an Apple Watch shows the card in its Smart Stack by itself, the most important first.</summary>
    /// <remarks>The order of the Tiles on Wear OS is the user's, so it does nothing there.</remarks>
    public IReadOnlyList<GlanceRelevance> RelevantWhen { get; init; } = [];
}
