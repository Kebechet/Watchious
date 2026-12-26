namespace Watchious.Controls;

/// <summary>
/// How much a button stands out. Each platform draws it in its own way, and one it doesn't have as the closest one it has.
/// </summary>
public enum ButtonStyle
{
    /// <summary>
    /// The platform's usual one. A Button is Filled on Wear OS, and gray on watchOS, where one in a List is the row itself. An
    /// IconButton is Tonal.
    /// </summary>
    Automatic,

    /// <summary>In the theme's Primary, for the main thing to do on a page.</summary>
    Filled,

    /// <summary>Quieter: on the theme's Surface on Wear OS, and in gray or a dark Primary on watchOS.</summary>
    Tonal,

    /// <summary>Only a line around it. watchOS has no such button and shows a Tonal one.</summary>
    Outlined,

    /// <summary>Only its text and icon.</summary>
    Plain,
}
