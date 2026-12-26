namespace Watchious.Controls;

/// <summary>How a Gauge looks.</summary>
/// <remarks>
/// SwiftUI marks the value on Circular and Linear. Material has no such marker, so Wear OS fills them up to the value.
/// </remarks>
public enum GaugeStyle
{
    /// <summary>SwiftUI's own choice on a watch: Linear.</summary>
    Automatic,

    /// <summary>
    /// A ring that is open at the bottom, with CurrentValueText inside, and in the gap the range's texts, or else Text.
    /// </summary>
    Circular,

    /// <summary>A closed ring that fills like a battery, with CurrentValueText inside, or else Text.</summary>
    CircularCapacity,

    /// <summary>A bar between the range's texts. CurrentValueText stands in for a missing MinimumText.</summary>
    Linear,

    /// <summary>
    /// A bar that fills up to the value, with Text above, CurrentValueText below and the range's texts at its ends.
    /// </summary>
    LinearCapacity,
}
