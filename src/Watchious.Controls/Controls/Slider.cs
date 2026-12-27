using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>A bar that a − and a + button fill, and the crown once the user touched the control.</summary>
/// <remarks>
/// On a screen that doesn't scroll it has the crown from the start.
/// <code>
/// &lt;Slider @bind-Value="volume" Maximum="10" Step="1" Description="Volume" /&gt;
/// </code>
/// </remarks>
public sealed class Slider : FocusableView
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

    /// <summary>The largest value. 1 by default.</summary>
    [Parameter]
    public double Maximum { get; set; } = 1;

    /// <summary>How far one tap, or one step of the crown, goes. By default a tenth of the range.</summary>
    /// <remarks>MAUI's has none, but on both watches a slider moves in steps.</remarks>
    [Parameter]
    public double? Step { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        SteppedValue.CheckRange(Minimum, Maximum, nameof(Minimum), nameof(Maximum));
        if (Step is not null)
        {
            SteppedValue.CheckStep(Step.Value, nameof(Step));
        }
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var tenth = Maximum > Minimum ? (Maximum - Minimum) / 10 : 1;
        builder.OpenElement(0, nameof(Slider));
        builder.AddAttribute(1, nameof(Value), ProtocolValue.Of(SteppedValue.Within(Value, Minimum, Maximum)));
        builder.AddAttribute(2, nameof(Minimum), ProtocolValue.Of(Minimum));
        builder.AddAttribute(3, nameof(Maximum), ProtocolValue.Of(Maximum));
        builder.AddAttribute(4, nameof(Step), ProtocolValue.Of(Step ?? tenth));
        builder.AddAttribute(5, "onchanged", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeChangedAsync));
        AddFocusAttributes(builder, 6);
        AddViewAttributes(builder);
        builder.CloseElement();
    }

    private Task OnNativeChangedAsync(NativeEventArgs args)
    {
        return SteppedValue.ChangeAsync(args, ValueChanged, Minimum, Maximum);
    }
}
