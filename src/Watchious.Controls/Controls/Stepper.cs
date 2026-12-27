using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>A value between a − and a + button, which the crown changes too once the user touched the control.</summary>
/// <remarks>
/// As the only control of a page it is Material's stepper on Wear OS, which fills the screen.
/// <code>
/// &lt;Stepper @bind-Value="reps" Maximum="30" Description="Reps" /&gt;
/// </code>
/// </remarks>
public sealed class Stepper : FocusableView
{
    /// <summary>The chosen value, between Minimum and Maximum.</summary>
    [Parameter]
    public double Value { get; set; }

    /// <summary>The user tapped − or +, or turned the crown. @bind-Value uses it.</summary>
    [Parameter]
    public EventCallback<double> ValueChanged { get; set; }

    /// <summary>The smallest value. 0 by default.</summary>
    [Parameter]
    public double Minimum { get; set; }

    /// <summary>The largest value. 100 by default.</summary>
    [Parameter]
    public double Maximum { get; set; } = 100;

    /// <summary>How far one tap, or one step of the crown, goes. 1 by default.</summary>
    [Parameter]
    public double Increment { get; set; } = 1;

    /// <summary>What is between the buttons instead of the Value.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        SteppedValue.CheckRange(Minimum, Maximum, nameof(Minimum), nameof(Maximum));
        SteppedValue.CheckStep(Increment, nameof(Increment));
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Stepper));
        builder.AddAttribute(1, nameof(Value), ProtocolValue.Of(SteppedValue.Within(Value, Minimum, Maximum)));
        builder.AddAttribute(2, nameof(Minimum), ProtocolValue.Of(Minimum));
        builder.AddAttribute(3, nameof(Maximum), ProtocolValue.Of(Maximum));
        builder.AddAttribute(4, nameof(Increment), ProtocolValue.Of(Increment));
        builder.AddAttribute(5, "onchanged", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeChangedAsync));
        AddFocusAttributes(builder, 6);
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
