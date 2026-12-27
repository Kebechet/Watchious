using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>A row with a date, which opens the watch's own screen to choose another one.</summary>
/// <remarks>
/// Both the row and that screen write the date as the watch's language does.
/// <code>
/// &lt;DatePicker Text="Race day" @bind-Date="raceDay" /&gt;
/// </code>
/// </remarks>
public sealed class DatePicker : View
{
    /// <summary>The picker's label, which screen readers also read.</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>The chosen date. Today, unless the page sets another one.</summary>
    [Parameter]
    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    /// <summary>The user chose another one. @bind-Date uses it.</summary>
    [Parameter]
    public EventCallback<DateOnly> DateChanged { get; set; }

    /// <summary>The first date that can be chosen: 1 January 1900, unless the page sets another one.</summary>
    [Parameter]
    public DateOnly MinimumDate { get; set; } = new(1900, 1, 1);

    /// <summary>The last date that can be chosen: 31 December 2100, unless the page sets another one.</summary>
    [Parameter]
    public DateOnly MaximumDate { get; set; } = new(2100, 12, 31);

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(DatePicker));
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, nameof(Date), ProtocolValue.Of(Date));
        builder.AddAttribute(3, nameof(MinimumDate), ProtocolValue.Of(MinimumDate));
        builder.AddAttribute(4, nameof(MaximumDate), ProtocolValue.Of(MaximumDate));
        builder.AddAttribute(5, "onselected", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeSelectedAsync));
        AddViewAttributes(builder);
        AddTextColor(builder);
        builder.CloseElement();
    }

    private Task OnNativeSelectedAsync(NativeEventArgs args)
    {
        // The page decides, as with Picker.
        return ProtocolValue.TryParseDate(args.Value, out var date) && date >= MinimumDate && date <= MaximumDate
            ? DateChanged.InvokeAsync(date)
            : Task.CompletedTask;
    }
}
