using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>A line of text.</summary>
/// <remarks>
/// On watchOS SwiftUI's TextField, which opens the system's input: keyboard, dictation and Scribble. On Wear OS a text field
/// that brings up the system's keyboard, which has a key for dictation.
/// <code>
/// &lt;TextField Placeholder="Name" @bind-Text="name" Completed="SaveAsync" /&gt;
/// </code>
/// </remarks>
public sealed class TextField : TextInput
{
    /// <summary>Whether the field shows dots instead of the letters.</summary>
    /// <remarks>
    /// ⚠️ Not for the password of an account on Wear OS: Google's quality guidelines forbid to ask for one on the watch, and
    /// sign-in goes through the phone (<see href="https://developer.android.com/docs/quality-guidelines/wear-app-quality" />,
    /// WO-P6).
    /// </remarks>
    [Parameter]
    public bool IsPassword { get; set; }

    /// <summary>
    /// Wear OS only, for a reply and the like: a tap opens the system's full-screen input, where the user picks between voice,
    /// keyboard, handwriting and emoji.
    /// </summary>
    /// <remarks>
    /// ⚠️ It always starts empty, and what the user writes replaces the Text. An Apple Watch does the same for any TextField,
    /// there with the Text to start from.
    /// </remarks>
    [Parameter]
    public bool UseSystemInput { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(TextField));
        AddInputAttributes(builder);
        builder.AddAttribute(8, nameof(IsPassword), IsPassword ? ProtocolValue.Of(true) : null);
        builder.AddAttribute(9, nameof(UseSystemInput), UseSystemInput && !IsPassword ? ProtocolValue.Of(true) : null);
        AddViewAttributes(builder);
        AddTextColor(builder);
        builder.CloseElement();
    }
}
