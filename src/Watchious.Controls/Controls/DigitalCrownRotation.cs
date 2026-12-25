using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// SwiftUI's digitalCrownRotation modifier as a wrapper: the crown turns Value from From through Through in steps of By,
// and the content shows it. On Wear OS the crown or the rotating bezel turns it, one step per detent. On a screen that
// scrolls, the crown scrolls until the user touches the content, as with a Picker.
public sealed class DigitalCrownRotation : View
{
    [Parameter]
    public double Value { get; set; }

    [Parameter]
    public EventCallback<double> ValueChanged { get; set; }

    [Parameter, EditorRequired]
    public double From { get; set; }

    [Parameter, EditorRequired]
    public double Through { get; set; }

    [Parameter]
    public double By { get; set; } = 1;

    // The space inside the control, around its content, on its background.
    [Parameter]
    public Thickness Padding { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected override void OnParametersSet()
    {
        SteppedValue.CheckStep(By, nameof(By));
        SteppedValue.CheckRange(From, Through, nameof(From), nameof(Through));
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(DigitalCrownRotation));
        builder.AddAttribute(1, nameof(Value), ProtocolValue.Of(Value));
        builder.AddAttribute(2, nameof(From), ProtocolValue.Of(From));
        builder.AddAttribute(3, nameof(Through), ProtocolValue.Of(Through));
        builder.AddAttribute(4, nameof(By), ProtocolValue.Of(By));
        builder.AddAttribute(5, nameof(Padding), Padding.ToProtocol());
        builder.AddAttribute(6, "onchanged", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeChangedAsync));
        AddViewAttributes(builder);
        builder.AddContent(ContentSequence, ChildContent);
        builder.CloseElement();
    }

    private Task OnNativeChangedAsync(NativeEventArgs args)
    {
        return SteppedValue.ChangeAsync(args, ValueChanged, From, Through);
    }
}
