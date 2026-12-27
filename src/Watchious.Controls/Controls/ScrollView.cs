using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// Content that may be higher than the screen, which the user scrolls with a finger or the crown, or a row that may be wider. For rows
/// below each other use a List.
/// </summary>
public sealed class ScrollView : ScrollableView
{
    /// <summary>
    /// Vertical is the content of a page. Horizontal is a control on a page, which is as high as its content and scrolls to the side.
    /// </summary>
    [Parameter]
    public ScrollOrientation Orientation { get; set; }

    /// <summary>The space around the content, which scrolls with it, on top of what keeps it off the screen's edges.</summary>
    [Parameter]
    public Thickness Padding { get; set; }

    /// <summary>
    /// What scrolls. Several controls are one below the other, or beside each other in a horizontal one, where an HStack in it sets their
    /// Spacing.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        // For the watches these are two controls: only the vertical one fills the page.
        if (Orientation == ScrollOrientation.Horizontal)
        {
            builder.OpenElement(0, "HorizontalScrollView");
        }
        else
        {
            builder.OpenElement(0, nameof(ScrollView));
        }

        builder.AddAttribute(1, nameof(Padding), Padding.ToProtocol());
        AddScrollAttributes(builder, 2);
        AddViewAttributes(builder);
        builder.AddContent(ContentSequence, ChildContent);
        builder.CloseElement();
    }
}
