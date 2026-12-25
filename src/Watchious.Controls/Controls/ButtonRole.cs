namespace Watchious.Controls;

// What a button does, which decides on its colors.
public enum ButtonRole
{
    // It deletes something, or can't be undone: in the theme's Error color.
    Destructive,

    // It leaves everything as it is. Without a Style of its own a Button is Outlined on Wear OS; on watchOS it looks like any other.
    Cancel,
}
