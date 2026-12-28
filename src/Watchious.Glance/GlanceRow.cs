namespace Watchious.Glance;

/// <summary>A row of a card, with a text and perhaps a value at its end.</summary>
/// <remarks>
/// <code>
/// Rows = [new GlanceRow("Run") { Icon = Icon.Run, Value = "5.2 km" }, new GlanceRow("Swim") { Icon = Icon.Swim, Value = "800 m" }]
/// </code>
/// </remarks>
/// <param name="Text">The text.</param>
public sealed record GlanceRow(GlanceText Text) : GlanceElement
{
    /// <summary>The value at the end of the row.</summary>
    public GlanceText? Value { get; init; }
}
