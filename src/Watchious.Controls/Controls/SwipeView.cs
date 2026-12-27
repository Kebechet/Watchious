using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// A row of a List that shows actions, such as "Delete", when the user swipes it to the side, as MAUI's: SwiftUI's swipeActions
/// on watchOS and Material's SwipeToReveal on Wear OS.
/// </summary>
/// <remarks>
/// On Wear OS a swipe across the whole row runs the first action. After an action the row comes back, unless the page has removed it.
/// <para>
/// Not a View, as the row is the control in it, with that one's properties. Several controls are below each other in one row.
/// Outside a List, or a Section or Virtualize of one, they are there without the actions.
/// </para>
/// <code>
/// &lt;SwipeView&gt;
///     &lt;RightItems&gt;&lt;SwipeItem Text="Delete" IsDestructive="true" OnInvoked="() => Delete(todo)" /&gt;&lt;/RightItems&gt;
///     &lt;ChildContent&gt;&lt;Button Text="@todo.Text" OnClick="() => Open(todo)" /&gt;&lt;/ChildContent&gt;
/// &lt;/SwipeView&gt;
/// </code>
/// </remarks>
public sealed class SwipeView : ComponentBase
{
    /// <summary>
    /// The SwipeItems at the end of the row, which a swipe from right to left shows. The first one is at the edge, and on Wear OS a
    /// swipe across the whole row runs it.
    /// </summary>
    /// <remarks>
    /// Wear OS shows two of all the actions, these first, and at the right side in every language. An Apple Watch has them at the
    /// left side of the row, and the LeftItems at the right side, in a language that is written from right to left.
    /// </remarks>
    [Parameter]
    public RenderFragment? RightItems { get; set; }

    /// <summary>The SwipeItems at the start of the row, which a swipe from left to right shows on an Apple Watch.</summary>
    /// <remarks>That swipe goes back on Wear OS, so there these come after the RightItems.</remarks>
    [Parameter]
    public RenderFragment? LeftItems { get; set; }

    /// <summary>The row.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(SwipeView));
        if (RightItems is not null)
        {
            builder.OpenElement(1, nameof(RightItems));
            builder.AddContent(2, RightItems);
            builder.CloseElement();
        }

        if (LeftItems is not null)
        {
            builder.OpenElement(3, nameof(LeftItems));
            builder.AddContent(4, LeftItems);
            builder.CloseElement();
        }

        builder.AddContent(5, ChildContent);
        builder.CloseElement();
    }
}
