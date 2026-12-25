using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// A value between a − and a + button, which the crown changes too once the user touched the control: <Stepper @bind-Value="reps"
// Maximum="30" Description="Reps" />. As the only control of a page it is Material's stepper on Wear OS, which fills the screen.
public sealed class Stepper : View
{
    [Parameter]
    public double Value { get; set; }

    [Parameter]
    public EventCallback<double> ValueChanged { get; set; }

    [Parameter]
    public double Minimum { get; set; }

    [Parameter]
    public double Maximum { get; set; } = 100;

    [Parameter]
    public double Increment { get; set; } = 1;

    // What is between the buttons instead of the Value.
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected override void OnParametersSet()
    {
        SteppedValue.CheckRange(Minimum, Maximum, nameof(Minimum), nameof(Maximum));
        SteppedValue.CheckStep(Increment, nameof(Increment));
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Stepper));
        builder.AddAttribute(1, nameof(Value), ProtocolValue.Of(SteppedValue.Within(Value, Minimum, Maximum)));
        builder.AddAttribute(2, nameof(Minimum), ProtocolValue.Of(Minimum));
        builder.AddAttribute(3, nameof(Maximum), ProtocolValue.Of(Maximum));
        builder.AddAttribute(4, nameof(Increment), ProtocolValue.Of(Increment));
        builder.AddAttribute(5, "onchanged", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeChangedAsync));
        AddViewAttributes(builder);
        AddTextColor(builder);
        builder.AddContent(ContentSequence, ChildContent);
        builder.CloseElement();
    }

    private Task OnNativeChangedAsync(NativeEventArgs args)
    {
        return SteppedValue.ChangeAsync(args, ValueChanged, Minimum, Maximum);
    }
}
