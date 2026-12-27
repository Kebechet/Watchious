using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// Rows the crown scrolls: SwiftUI's List on watchOS, and on Wear OS a TransformingLazyColumn, which composes only the rows on
/// the screen and shapes them to the round display.
/// </summary>
public sealed class List : View
{
    /// <summary>How the rows look while they scroll, and whether one of them comes to rest in the middle.</summary>
    [Parameter]
    public ListStyle Style { get; set; }

    /// <summary>The rows: each control is one. Sections group them.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(List));
        builder.AddAttribute(1, nameof(Style), Style == ListStyle.Automatic ? null : Style.ToString());
        AddViewAttributes(builder);
        builder.AddContent(ContentSequence, ChildContent);
        builder.CloseElement();
    }
}
