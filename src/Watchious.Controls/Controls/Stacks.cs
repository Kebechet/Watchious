using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// Like SwiftUI: children are centered unless their HorizontalOptions (VStack) or VerticalOptions (HStack) say
// otherwise, and without Spacing each platform uses its default spacing.
public sealed class VStack : View
{
    [Parameter]
    public double? Spacing { get; set; }

    // The space inside the control, around its content, on its background.
    [Parameter]
    public Thickness Padding { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(VStack));
        builder.AddAttribute(1, nameof(Spacing), ProtocolValue.Of(Spacing));
        builder.AddAttribute(2, nameof(Padding), Padding.ToProtocol());
        AddViewAttributes(builder);
        builder.AddContent(ContentSequence, ChildContent);
        builder.CloseElement();
    }
}

public sealed class HStack : View
{
    [Parameter]
    public double? Spacing { get; set; }

    // The space inside the control, around its content, on its background.
    [Parameter]
    public Thickness Padding { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(HStack));
        builder.AddAttribute(1, nameof(Spacing), ProtocolValue.Of(Spacing));
        builder.AddAttribute(2, nameof(Padding), Padding.ToProtocol());
        AddViewAttributes(builder);
        builder.AddContent(ContentSequence, ChildContent);
        builder.CloseElement();
    }
}
