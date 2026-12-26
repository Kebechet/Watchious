using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>Controls on top of each other, the last one on top. SwiftUI's ZStack.</summary>
/// <remarks>
/// It is as large as the largest of them, and places each by its HorizontalOptions and VerticalOptions, in the middle without
/// them. Its own Fill makes it as wide as its parent, and on a page that doesn't scroll as high as its share of the page.
/// </remarks>
public sealed class ZStack : View
{
    /// <summary>The space inside the control, around its content, on its background.</summary>
    [Parameter]
    public Thickness Padding { get; set; }

    /// <summary>The controls, from the back to the front.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(ZStack));
        builder.AddAttribute(1, nameof(Padding), Padding.ToProtocol());
        AddViewAttributes(builder);
        builder.AddContent(ContentSequence, ChildContent);
        builder.CloseElement();
    }
}
