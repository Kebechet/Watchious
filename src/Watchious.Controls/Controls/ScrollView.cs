using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// Content that may be higher than the screen, which the user scrolls with a finger or the crown. For rows use a List.
/// </summary>
public sealed class ScrollView : ScrollableView
{
    /// <summary>The space around the content, which scrolls with it, on top of what keeps it off the screen's edges.</summary>
    [Parameter]
    public Thickness Padding { get; set; }

    /// <summary>What scrolls. Several controls are one below the other.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(ScrollView));
        builder.AddAttribute(1, nameof(Padding), Padding.ToProtocol());
        AddScrollAttributes(builder, 2);
        AddViewAttributes(builder);
        builder.AddContent(ContentSequence, ChildContent);
        builder.CloseElement();
    }
}
