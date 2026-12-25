using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// SwiftUI's: its children on top of each other, the last one on top. It is as large as the largest of them, and places each by its
// HorizontalOptions and VerticalOptions, in the middle without them. Its own Fill makes it as wide as its parent, and on a page that
// doesn't scroll as high as its share of the page.
public sealed class ZStack : View
{
    // The space inside the control, around its content, on its background.
    [Parameter]
    public Thickness Padding { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(ZStack));
        builder.AddAttribute(1, nameof(Padding), Padding.ToProtocol());
        AddViewAttributes(builder);
        builder.AddContent(ContentSequence, ChildContent);
        builder.CloseElement();
    }
}
