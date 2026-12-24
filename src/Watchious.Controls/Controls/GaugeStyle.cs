namespace Watchious.Controls;

// SwiftUI marks the value on Circular and Linear. Material has no such marker, so Wear OS fills them up to the value.
public enum GaugeStyle
{
    // SwiftUI's own choice on a watch: Linear.
    Automatic,
    // A ring that is open at the bottom, with CurrentValueText inside, and in the gap the range's texts, or else Text.
    Circular,
    // A closed ring that fills like a battery, with CurrentValueText inside, or else Text.
    CircularCapacity,
    // A bar between the range's texts. CurrentValueText stands in for a missing MinimumText.
    Linear,
    // A bar that fills up to the value, with Text above, CurrentValueText below and the range's texts at its ends.
    LinearCapacity,
}
