using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// SwiftUI's: shows only the first of its children that fits the space there is without wrapping its texts, or the last one if none
// does. For a layout that shows less on a small watch, or with a large text size.
public sealed class ViewThatFits : View
{
    // The directions in which a child has to fit. With only Vertical its texts may wrap.
    [Parameter]
    public Axes Axes { get; set; } = Axes.Horizontal | Axes.Vertical;

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(ViewThatFits));
        builder.AddAttribute(1, nameof(Axes), Axes == (Axes.Horizontal | Axes.Vertical) ? null : Axes.ToString());
        AddViewAttributes(builder);
        builder.AddContent(ContentSequence, ChildContent);
        builder.CloseElement();
    }
}
