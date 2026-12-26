using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>A text of several lines, such as a note, under MAUI's name.</summary>
/// <remarks>
/// It is three lines high and grows with its text, or has the HeightRequest. ⚠️ The Apple Watch's keyboard and Google's on Wear
/// OS have no key for a new line, and show the ones in the Text as spaces. They stay in the Text.
/// <code>
/// &lt;Editor Placeholder="Note" @bind-Text="note" /&gt;
/// </code>
/// </remarks>
public sealed class Editor : TextInput
{
    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Editor));
        AddInputAttributes(builder);
        AddViewAttributes(builder);
        AddTextColor(builder);
        builder.CloseElement();
    }
}
