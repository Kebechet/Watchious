using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>Controls below each other.</summary>
/// <remarks>
/// Like SwiftUI: children are centered unless their HorizontalOptions say otherwise, and without Spacing each platform uses its
/// default spacing.
/// </remarks>
public sealed class VStack : View
{
    /// <summary>The space between the controls. By default the watch's own.</summary>
    [Parameter]
    public double? Spacing { get; set; }

    /// <summary>The space inside the control, around its content, on its background.</summary>
    [Parameter]
    public Thickness Padding { get; set; }

    /// <summary>The controls, from the top down.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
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

/// <summary>Controls next to each other.</summary>
/// <remarks>
/// Like SwiftUI: children are centered unless their VerticalOptions say otherwise, and without Spacing each platform uses its
/// default spacing.
/// </remarks>
public sealed class HStack : View
{
    /// <summary>The space between the controls. By default the watch's own.</summary>
    [Parameter]
    public double? Spacing { get; set; }

    /// <summary>The space inside the control, around its content, on its background.</summary>
    [Parameter]
    public Thickness Padding { get; set; }

    /// <summary>
    /// The controls, from the start to the end: from left to right, or from right to left in a right-to-left layout.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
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
