namespace Watchious.Controls;

/// <summary>How a Picker shows its options.</summary>
public enum PickerStyle
{
    /// <summary>NavigationLink in a List, and Wheel anywhere else.</summary>
    Automatic,

    /// <summary>A wheel that the finger or the crown turns. In a List it takes the swipes that would scroll that.</summary>
    Wheel,

    /// <summary>A row with the chosen option, which opens a screen with all of them.</summary>
    NavigationLink,
}
