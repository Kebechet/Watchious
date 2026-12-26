using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>A wheel of options the crown turns: SwiftUI's Picker on watchOS, Wear OS's Picker.</summary>
/// <remarks>
/// In a List, watchOS shows it as a row that opens the options instead.
/// <code>
/// &lt;Picker Text="Reps" Items="@reps" @bind-SelectedIndex="selected" /&gt;
/// </code>
/// </remarks>
public sealed class Picker : View
{
    // Sent as one attribute with the items on separate lines, so an item's own line breaks become spaces.
    private const char ItemSeparator = '\n';

    /// <summary>The picker's label, which screen readers also read.</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>The texts to choose from.</summary>
    [Parameter]
    public IReadOnlyList<string> Items { get; set; } = [];

    /// <summary>The place of the chosen text in Items, from 0 on.</summary>
    [Parameter]
    public int SelectedIndex { get; set; }

    /// <summary>The user chose another one. @bind-SelectedIndex uses it.</summary>
    [Parameter]
    public EventCallback<int> SelectedIndexChanged { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Picker));
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, nameof(Items), string.Join(ItemSeparator, Items.Select(item => item.ReplaceLineEndings(" "))));
        builder.AddAttribute(3, nameof(SelectedIndex), ProtocolValue.Of(SelectedIndex));
        builder.AddAttribute(4, "onselected", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeSelectedAsync));
        AddViewAttributes(builder);
        builder.CloseElement();
    }

    private Task OnNativeSelectedAsync(NativeEventArgs args)
    {
        if (!ProtocolValue.TryParseInt(args.Value, out var index) || index < 0 || index >= Items.Count)
        {
            return Task.CompletedTask;
        }

        // The page decides, as with Toggle: a page that refuses the new index keeps the picker where it was.
        return SelectedIndexChanged.InvokeAsync(index);
    }
}
