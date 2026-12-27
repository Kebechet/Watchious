namespace Watchious.Controls;

/// <summary>Which way a ScrollView scrolls.</summary>
public enum ScrollOrientation
{
    /// <summary>Down, with a finger or the crown.</summary>
    Vertical,

    /// <summary>
    /// To the side, with a finger. On Wear OS a swipe to the right at the start of the content goes back, as anywhere else on the
    /// page.
    /// </summary>
    Horizontal,
}
