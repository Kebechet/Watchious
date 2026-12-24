using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// SwiftUI's Gauge: a value in a range, shown as a ring or a bar, with optional labels.
public sealed class Gauge : View
{
    [Parameter]
    public double Value { get; set; }

    [Parameter]
    public double From { get; set; }

    [Parameter]
    public double Through { get; set; } = 1;

    // What the gauge measures. Screen readers say it, and GaugeStyle tells where it shows.
    [Parameter]
    public string? Text { get; set; }

    [Parameter]
    public string? CurrentValueText { get; set; }

    [Parameter]
    public string? MinimumText { get; set; }

    [Parameter]
    public string? MaximumText { get; set; }

    [Parameter]
    public GaugeStyle Style { get; set; }

    protected override void OnParametersSet()
    {
        if (!(From <= Through))
        {
            throw new ArgumentOutOfRangeException(nameof(Through), Through, $"Through must not be less than From ({From}).");
        }
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Gauge));
        builder.AddAttribute(1, nameof(Value), ProtocolValue.Of(double.IsNaN(Value) ? From : Math.Clamp(Value, From, Through)));
        builder.AddAttribute(2, nameof(From), ProtocolValue.Of(From));
        builder.AddAttribute(3, nameof(Through), ProtocolValue.Of(Through));
        builder.AddAttribute(4, nameof(Text), Text);
        builder.AddAttribute(5, nameof(CurrentValueText), CurrentValueText);
        builder.AddAttribute(6, nameof(MinimumText), MinimumText);
        builder.AddAttribute(7, nameof(MaximumText), MaximumText);
        builder.AddAttribute(8, nameof(Style), Style.ToString());
        AddViewAttributes(builder);
        builder.CloseElement();
    }
}
