using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// A text of several lines, such as a note, under MAUI's name. It is three lines high and grows with its text, or has the HeightRequest.
// ⚠️ The Apple Watch's keyboard and Google's on Wear OS have no key for a new line, and show the ones in the Text as spaces. They stay in
// the Text.
// <Editor Placeholder="Note" @bind-Text="note" />
public sealed class Editor : TextInput
{
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Editor));
        AddInputAttributes(builder);
        AddViewAttributes(builder);
        AddTextColor(builder);
        builder.CloseElement();
    }
}
