using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>One of several options, on a wheel that the crown turns, or as a row that opens them.</summary>
/// <remarks>
/// In a List it is such a row, unless its Style says otherwise. A RadioButtonGroup shows a few options as rows of the page itself.
/// <code>
/// &lt;Picker Text="Reps" Items="@reps" @bind-SelectedIndex="selected" /&gt;
/// </code>
/// </remarks>
public sealed class Picker : FocusableView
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

    /// <summary>Whether it is a wheel or a row that opens the options.</summary>
    [Parameter]
    public PickerStyle Style { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Picker));
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, nameof(Items), string.Join(ItemSeparator, Items.Select(item => item.ReplaceLineEndings(" "))));
        builder.AddAttribute(3, nameof(SelectedIndex), ProtocolValue.Of(SelectedIndex));
        builder.AddAttribute(4, "onselected", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeSelectedAsync));
        builder.AddAttribute(5, nameof(Style), Style == PickerStyle.Automatic ? null : Style.ToString());
        AddFocusAttributes(builder, 6);
        AddViewAttributes(builder);
        AddTextColor(builder);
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
