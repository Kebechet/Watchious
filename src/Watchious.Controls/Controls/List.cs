using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// Rows the crown scrolls: SwiftUI's List on watchOS, and on Wear OS a TransformingLazyColumn, which composes only the rows on
/// the screen and shapes them to the round display.
/// </summary>
public sealed class List : ScrollableView
{
    private bool _isLoading;
    private int _refreshes;

    /// <summary>How the rows look while they scroll, and whether one of them comes to rest in the middle.</summary>
    [Parameter]
    public ListStyle Style { get; set; }

    /// <summary>
    /// The user has pulled the list down at its top, to load its rows again. The watch shows a spinner until the handler's task ends.
    /// </summary>
    [Parameter]
    public EventCallback Refreshing { get; set; }

    /// <summary>
    /// Shows the spinner of a pulled list also while the app loads the rows by itself. For a pull it shows without this.
    /// </summary>
    [Parameter]
    public bool IsRefreshing { get; set; }

    /// <summary>The rows: each control is one. Sections group them.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Scrolls to a row.</summary>
    /// <remarks>
    /// For a row of a Virtualize there is its own ScrollToAsync, which takes the item.
    /// </remarks>
    /// <param name="index">
    /// The number of the row from the top, from 0, with those of a Section and of a Virtualize. Headers and footers don't count. The
    /// last row for a larger one.
    /// </param>
    /// <param name="position">Where on the screen the row is then, as far as the list reaches.</param>
    /// <param name="isAnimated">Whether the user sees the way there.</param>
    /// <returns><inheritdoc cref="View.ScrollIntoViewAsync" path="/returns" /></returns>
    public Task ScrollToAsync(int index, ScrollToPosition position = ScrollToPosition.MakeVisible, bool isAnimated = true)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return ScrollToAsync($"Row {ProtocolValue.Of(index)} {position}", isAnimated);
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(List));
        builder.AddAttribute(1, nameof(Style), Style == ListStyle.Automatic ? null : Style.ToString());
        AddScrollAttributes(builder, 2);
        builder.AddAttribute(5, nameof(IsRefreshing), IsRefreshing || _isLoading ? ProtocolValue.Of(true) : null);
        // A handler may end at once, without a render in between. Then only this tells the watch that it has run.
        builder.AddAttribute(6, "Refreshes", _refreshes == 0 ? null : ProtocolValue.Of(_refreshes));
        if (Refreshing.HasDelegate)
        {
            builder.AddAttribute(7, "onrefreshing", EventCallback.Factory.Create(this, RefreshAsync));
        }

        AddViewAttributes(builder);
        // For the Virtualize in it, which renders its last rows first where the list starts at its end.
        builder.OpenComponent<CascadingValue<List>>(ContentSequence);
        builder.AddComponentParameter(ContentSequence + 1, nameof(CascadingValue<List>.Value), this);
        builder.AddComponentParameter(ContentSequence + 2, nameof(CascadingValue<List>.IsFixed), true);
        builder.AddComponentParameter(ContentSequence + 3, nameof(CascadingValue<List>.ChildContent), ChildContent);
        builder.CloseComponent();
        builder.CloseElement();
    }

    private async Task RefreshAsync()
    {
        _isLoading = true;
        try
        {
            await Refreshing.InvokeAsync();
        }
        finally
        {
            _isLoading = false;
            _refreshes++;
            // Blazor doesn't render after a handler that failed.
            StateHasChanged();
        }
    }
}
