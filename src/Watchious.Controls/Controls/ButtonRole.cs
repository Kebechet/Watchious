namespace Watchious.Controls;

/// <summary>What a button does, which decides on its colors.</summary>
public enum ButtonRole
{
    /// <summary>It deletes something, or can't be undone: in the theme's Error color.</summary>
    Destructive,

    /// <summary>
    /// It leaves everything as it is. Without a Style of its own a Button is Outlined on Wear OS; on watchOS it looks like any
    /// other.
    /// </summary>
    Cancel,
}
