using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// Pages next to each other on one page of the app, such as a workout's metrics and its buttons, with dots that tell which one
/// is shown. SwiftUI's TabView.
/// </summary>
/// <remarks>
/// It fills the page, like a List.
/// <code>
/// &lt;TabView @bind-SelectedIndex="shown"&gt;
///     &lt;Tab&gt;…&lt;/Tab&gt;
///     &lt;Tab&gt;…&lt;/Tab&gt;
/// &lt;/TabView&gt;
/// </code>
/// </remarks>
public sealed class TabView : View
{
    private int _shownIndex;
    private int? _lastSelectedIndex;

    /// <summary>Whether the tabs are one above the other or side by side.</summary>
    [Parameter]
    public TabViewStyle Style { get; set; }

    /// <summary>
    /// The shown Tab, from 0. Setting it turns to another one. The user turns them without it too, and the page can't refuse
    /// that.
    /// </summary>
    [Parameter]
    public int SelectedIndex { get; set; }

    /// <summary>The user has turned to another Tab. @bind-SelectedIndex uses it.</summary>
    [Parameter]
    public EventCallback<int> SelectedIndexChanged { get; set; }

    /// <summary>Its Tabs. Anything else in it isn't shown.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (SelectedIndex != _lastSelectedIndex)
        {
            _lastSelectedIndex = SelectedIndex;
            _shownIndex = SelectedIndex;
        }
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(TabView));
        builder.AddAttribute(1, nameof(Style), Style.ToString());
        builder.AddAttribute(2, nameof(SelectedIndex), ProtocolValue.Of(_shownIndex));
        builder.AddAttribute(3, "onselected", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeSelectedAsync));
        AddViewAttributes(builder);
        builder.AddContent(ContentSequence, ChildContent);
        builder.CloseElement();
    }

    private Task OnNativeSelectedAsync(NativeEventArgs args)
    {
        if (!ProtocolValue.TryParseInt(args.Value, out var index) || index < 0)
        {
            return Task.CompletedTask;
        }

        // The watch has turned them already. This tells the inspector and a test, and is there when the watch needs the whole page again.
        _shownIndex = index;
        return SelectedIndexChanged.InvokeAsync(index);
    }
}
