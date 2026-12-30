using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>A row with how long something takes, which opens a screen to choose another duration.</summary>
/// <remarks>
/// For a timer or a pause. A TimePicker is for a time of day.
/// <code>
/// &lt;DurationPicker Text="Pause" Units="DurationUnits.MinutesSeconds" @bind-Duration="pause" /&gt;
/// </code>
/// </remarks>
public sealed class DurationPicker : View
{
    /// <summary>The picker's label, which screen readers also read.</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>The chosen duration, in whole seconds.</summary>
    [Parameter]
    public TimeSpan Duration { get; set; }

    /// <summary>The user chose another one. @bind-Duration uses it.</summary>
    [Parameter]
    public EventCallback<TimeSpan> DurationChanged { get; set; }

    /// <summary>What the user chooses, which also says how long it can be.</summary>
    [Parameter]
    public DurationUnits Units { get; set; }

    private int LongestSeconds => Units switch
    {
        DurationUnits.HoursMinutes => (100 * 60 * 60) - 60,
        DurationUnits.MinutesSeconds => (60 * 60) - 1,
        _ => (100 * 60 * 60) - 1,
    };

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(DurationPicker));
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, nameof(Duration), ProtocolValue.Of((int)Math.Clamp(Duration.TotalSeconds, 0, LongestSeconds)));
        builder.AddAttribute(3, nameof(Units), Units.ToString());
        builder.AddAttribute(4, "onselected", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeSelectedAsync));
        AddViewAttributes(builder);
        AddTextColor(builder);
        builder.CloseElement();
    }

    private Task OnNativeSelectedAsync(NativeEventArgs args)
    {
        // The page decides, as with Picker.
        return ProtocolValue.TryParseInt(args.Value, out var seconds) && seconds >= 0 && seconds <= LongestSeconds
            ? DurationChanged.InvokeAsync(TimeSpan.FromSeconds(seconds))
            : Task.CompletedTask;
    }
}
