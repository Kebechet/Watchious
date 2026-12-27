namespace Watchious.Controls;

/// <summary>Where on the screen a row or a control is after a List or ScrollView has scrolled to it. As MAUI's.</summary>
public enum ScrollToPosition
{
    /// <summary>Anywhere: it scrolls only as far as needed, and not at all when the whole of it is on the screen.</summary>
    MakeVisible,

    /// <summary>At the top.</summary>
    Start,

    /// <summary>In the middle.</summary>
    Center,

    /// <summary>At the bottom.</summary>
    End,
}
