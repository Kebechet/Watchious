using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>The rows of a List, or of a Section in it, for a long list of items such as messages.</summary>
/// <remarks>
/// As Blazor's own, which needs a browser, it renders only the rows on the screen and a few around them: the watch tells which
/// ones it shows.
/// <code>
/// &lt;List&gt;&lt;Virtualize Items="messages" Context="message"&gt;&lt;Card Title="@message.Sender" /&gt;&lt;/Virtualize&gt;&lt;/List&gt;
/// </code>
/// </remarks>
public sealed class Virtualize<TItem> : ComponentBase, IHandleEvent
{
    // Rendered beyond the rows on the screen, for the time until the watch has the next ones. Moved once half of them are used up,
    // instead of with each row.
    private const int RowsAround = 10;

    private readonly ItemIds<TItem> _ids = new();
    // What the watch shows, and what is rendered. A last one before the first one is none.
    private (int First, int Last) _shown = (0, -1);
    private (int First, int Last) _rendered = (0, -1);
    private int? _askedAtCount;
    private bool _isAskingForMore;

    /// <summary>
    /// The items: a List&lt;T&gt;, an array, or an ObservableCollection&lt;T&gt;, for example. The page renders again after a
    /// change of it, as with @foreach.
    /// </summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<TItem> Items { get; set; } = [];

    /// <summary>
    /// The row of an item. Several controls are below each other in one row. What a component in it remembers is gone once the
    /// row is far from the screen.
    /// </summary>
    [Parameter]
    public RenderFragment<TItem>? ChildContent { get; set; }

    /// <summary>
    /// What an item keeps when it changes, such as its Id. Without it, the changed one is another row unless it is equal.
    /// </summary>
    [Parameter]
    public Func<TItem, object>? ItemKey { get; set; }

    /// <summary>
    /// When to load more: when no more than this many items are below the screen, RemainingItemsThresholdReached comes. As
    /// MAUI's. 5 by default.
    /// </summary>
    [Parameter]
    public int RemainingItemsThreshold { get; set; } = 5;

    /// <summary>Only a few items are left below the screen: load more, and add them to the Items.</summary>
    /// <remarks>It comes again only for another number of Items, or when the user has scrolled back.</remarks>
    [Parameter]
    public EventCallback RemainingItemsThresholdReached { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        UpdateItems();
        MoveRendered();
    }

    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender)
    {
        return AskForMoreAsync();
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "Virtualize");
        builder.AddAttribute(1, "ItemIds", _ids.Ranges);
        builder.AddAttribute(2, "onrange", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeRangeAsync));
        for (var index = _rendered.First; index <= _rendered.Last; index++)
        {
            var id = _ids[index];
            builder.OpenElement(3, "VirtualizeItem");
            builder.SetKey(id);
            builder.AddAttribute(4, "ItemId", ProtocolValue.Of(id));
            builder.AddContent(5, ChildContent, Items[index]);
            builder.CloseElement();
        }

        builder.CloseElement();
    }

    // Without ComponentBase's render after each event, as most of them change nothing here.
    Task IHandleEvent.HandleEventAsync(EventCallbackWorkItem callback, object? arg)
    {
        return callback.InvokeAsync(arg);
    }

    // The indexes of the first and the last row on the screen, such as "12 17".
    private Task OnNativeRangeAsync(NativeEventArgs args)
    {
        var parts = (args.Value ?? "").Split(' ');
        if (parts.Length != 2 || !ProtocolValue.TryParseInt(parts[0], out var first) || !ProtocolValue.TryParseInt(parts[1], out var last)
            || first < 0 || last < first)
        {
            return Task.CompletedTask;
        }

        // The page may have changed them and not rendered yet.
        var hasChanged = Items.Count != _ids.Count && UpdateItems();
        _shown = (first, last);
        if (MoveRendered() || hasChanged)
        {
            StateHasChanged();
        }

        return AskForMoreAsync();
    }

    private bool UpdateItems()
    {
        var shownIds = Enumerable.Range(_shown.First, _shown.Last - _shown.First + 1).Where(index => index < _ids.Count).Select(index => _ids[index]).ToList();
        if (!_ids.Update(Items, ItemKey))
        {
            return false;
        }

        // At its start the list stays there. Else the watch goes on showing the same rows, wherever they are now.
        var kept = _shown.First == 0 ? -1 : shownIds.FindIndex(id => _ids.IndexOf(id) >= 0);
        if (kept >= 0)
        {
            var distance = _ids.IndexOf(shownIds[kept]) - (_shown.First + kept);
            _shown = (_shown.First + distance, _shown.Last + distance);
            _rendered = (_rendered.First + distance, _rendered.Last + distance);
        }

        return true;
    }

    private bool MoveRendered()
    {
        var last = Items.Count - 1;
        _shown = Within(_shown, last);
        var before = _rendered;
        _rendered = Within(_rendered, last);
        var isNearFirst = _rendered.First > 0 && _shown.First - _rendered.First < RowsAround / 2;
        var isNearLast = _rendered.Last < last && _rendered.Last - _shown.Last < RowsAround / 2;
        if (isNearFirst || isNearLast)
        {
            _rendered = Within((_shown.First - RowsAround, _shown.Last + RowsAround), last);
        }

        return _rendered != before;
    }

    private static (int First, int Last) Within((int First, int Last) range, int last)
    {
        return (Math.Clamp(range.First, 0, Math.Max(last, 0)), Math.Min(range.Last, last));
    }

    private async Task AskForMoreAsync()
    {
        if (_isAskingForMore)
        {
            return;
        }

        _isAskingForMore = true;
        try
        {
            while (NeedsMore())
            {
                _askedAtCount = Items.Count;
                await RemainingItemsThresholdReached.InvokeAsync();
            }
        }
        finally
        {
            _isAskingForMore = false;
        }
    }

    private bool NeedsMore()
    {
        if (!RemainingItemsThresholdReached.HasDelegate || _shown.Last < 0)
        {
            return false;
        }

        if (Items.Count - 1 - _shown.Last > RemainingItemsThreshold)
        {
            _askedAtCount = null;
            return false;
        }

        return _askedAtCount != Items.Count;
    }
}
