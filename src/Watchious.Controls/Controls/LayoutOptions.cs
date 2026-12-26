namespace Watchious.Controls;

/// <summary>
/// MAUI's LayoutOptions, a control's HorizontalOptions and VerticalOptions: where it sits in the space its parent gives it.
/// </summary>
/// <remarks>
/// As in MAUI, a stack ignores its children's options along its own direction: a VStack (and a ScrollView, a List row) places a
/// child by its HorizontalOptions within its own width, an HStack by its VerticalOptions within the row's height. A VStack
/// spans the width it is given unless it is in an HStack or its own Start, Center or End keep it as wide as its widest child. A
/// page without a List or ScrollView places its content by both and centers it otherwise; a child with VerticalOptions there
/// takes an equal share of the height the others leave. A ZStack places a child by both within its own size, and a Grid within
/// the child's column and row. Start, Center and End keep the control's own size. Fill stretches a VStack, Button, TextField,
/// Editor or labeled Toggle across the width and centers any other control; nothing but a ZStack on such a page stretches
/// vertically, and a linear ProgressView always spans the width. Without options a control stays where Watchious puts it:
/// centered, with a Button, TextField, labeled Toggle or linear ProgressView across the width of a vertical stack.
/// </remarks>
public enum LayoutOptions
{
    /// <summary>
    /// Its own size, at the start: on the left, or on the right in a right-to-left layout, and vertically at the top.
    /// </summary>
    Start,

    /// <summary>Its own size, in the middle.</summary>
    Center,

    /// <summary>
    /// Its own size, at the end: on the right, or on the left in a right-to-left layout, and vertically at the bottom.
    /// </summary>
    End,

    /// <summary>Across all of the space, for the controls that can stretch.</summary>
    Fill,
}
