using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>A row with a time of day, which opens the watch's own screen to choose another one.</summary>
/// <remarks>
/// Both the row and that screen use the 12 or 24 hours that the user has set on the watch. A DurationPicker is for how long something takes.
/// <code>
/// &lt;TimePicker Text="Wake up" @bind-Time="wakeUp" /&gt;
/// </code>
/// </remarks>
public sealed class TimePicker : View
{
    /// <summary>The picker's label, which screen readers also read.</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>The chosen time.</summary>
    [Parameter]
    public TimeOnly Time { get; set; }

    /// <summary>The user chose another one. @bind-Time uses it.</summary>
    [Parameter]
    public EventCallback<TimeOnly> TimeChanged { get; set; }

    /// <summary>Whether the user chooses the seconds as well. Without them a new time has none.</summary>
    [Parameter]
    public bool ShowsSeconds { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(TimePicker));
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, nameof(Time), ProtocolValue.Of(Time));
        builder.AddAttribute(3, nameof(ShowsSeconds), ShowsSeconds ? ProtocolValue.Of(true) : null);
        builder.AddAttribute(4, "onselected", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeSelectedAsync));
        AddViewAttributes(builder);
        AddTextColor(builder);
        builder.CloseElement();
    }

    private Task OnNativeSelectedAsync(NativeEventArgs args)
    {
        // The page decides, as with Picker.
        return ProtocolValue.TryParseTime(args.Value, out var time)
            ? TimeChanged.InvokeAsync(ShowsSeconds ? time : new TimeOnly(time.Hour, time.Minute))
            : Task.CompletedTask;
    }
}
