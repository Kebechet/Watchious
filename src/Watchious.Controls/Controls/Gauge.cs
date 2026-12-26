using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>SwiftUI's Gauge: a value in a range, shown as a ring or a bar, with optional labels.</summary>
public sealed class Gauge : View
{
    /// <summary>What the gauge shows, between From and Through.</summary>
    [Parameter]
    public double Value { get; set; }

    /// <summary>Where the gauge starts. 0 by default.</summary>
    [Parameter]
    public double From { get; set; }

    /// <summary>Where the gauge ends. 1 by default.</summary>
    [Parameter]
    public double Through { get; set; } = 1;

    /// <summary>What the gauge measures. Screen readers say it, and GaugeStyle tells where it shows.</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>The value as a text, such as "72".</summary>
    [Parameter]
    public string? CurrentValueText { get; set; }

    /// <summary>The text at the start of the range.</summary>
    [Parameter]
    public string? MinimumText { get; set; }

    /// <summary>The text at the end of the range.</summary>
    [Parameter]
    public string? MaximumText { get; set; }

    /// <summary>A ring or a bar.</summary>
    [Parameter]
    public GaugeStyle Style { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        SteppedValue.CheckRange(From, Through, nameof(From), nameof(Through));
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Gauge));
        builder.AddAttribute(1, nameof(Value), ProtocolValue.Of(SteppedValue.Within(Value, From, Through)));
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
