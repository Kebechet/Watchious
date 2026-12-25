using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// A bar that a − and a + button fill, and the crown once the user touched the control: <Slider @bind-Value="volume" Maximum="10" Step="1"
// Description="Volume" />. On a screen that doesn't scroll it has the crown from the start.
public sealed class Slider : View
{
    [Parameter]
    public double Value { get; set; }

    [Parameter]
    public EventCallback<double> ValueChanged { get; set; }

    [Parameter]
    public double Minimum { get; set; }

    [Parameter]
    public double Maximum { get; set; } = 1;

    // MAUI's has none, but on both watches a slider moves in steps. By default a tenth of the range.
    [Parameter]
    public double? Step { get; set; }

    protected override void OnParametersSet()
    {
        SteppedValue.CheckRange(Minimum, Maximum, nameof(Minimum), nameof(Maximum));
        if (Step is not null)
        {
            SteppedValue.CheckStep(Step.Value, nameof(Step));
        }
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var tenth = Maximum > Minimum ? (Maximum - Minimum) / 10 : 1;
        builder.OpenElement(0, nameof(Slider));
        builder.AddAttribute(1, nameof(Value), ProtocolValue.Of(SteppedValue.Within(Value, Minimum, Maximum)));
        builder.AddAttribute(2, nameof(Minimum), ProtocolValue.Of(Minimum));
        builder.AddAttribute(3, nameof(Maximum), ProtocolValue.Of(Maximum));
        builder.AddAttribute(4, nameof(Step), ProtocolValue.Of(Step ?? tenth));
        builder.AddAttribute(5, "onchanged", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeChangedAsync));
        AddViewAttributes(builder);
        builder.CloseElement();
    }

    private Task OnNativeChangedAsync(NativeEventArgs args)
    {
        return SteppedValue.ChangeAsync(args, ValueChanged, Minimum, Maximum);
    }
}
