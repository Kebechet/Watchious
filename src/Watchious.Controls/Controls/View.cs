using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// What every control has, under the names of MAUI's View and VisualElement. The controls on the edges of a Wear OS screen
// (the Wear namespace) have no place in the layout, and so aren't one. From the outside in: the Margin, the size (a
// WidthRequest includes the Padding), the Background, the Padding and the control itself, in the middle of a size that is
// larger than it. No size is larger than the space there is.
public abstract class View : ComponentBase
{
    // Behind the control's own attributes and before its content, as Blazor compares them in this order.
    private const int FirstSequence = 100;

    private protected const int ContentSequence = 200;

    private protected View()
    {
    }

    [Parameter]
    public LayoutOptions? HorizontalOptions { get; set; }

    [Parameter]
    public LayoutOptions? VerticalOptions { get; set; }

    // The space around the control, outside its background.
    [Parameter]
    public Thickness Margin { get; set; }

    [Parameter]
    public double? WidthRequest { get; set; }

    [Parameter]
    public double? HeightRequest { get; set; }

    [Parameter]
    public double? MinimumWidthRequest { get; set; }

    [Parameter]
    public double? MinimumHeightRequest { get; set; }

    // Without it the control and its place are gone from the screen. Unlike with @if, the components in it stay, with
    // their fields.
    [Parameter]
    public bool IsVisible { get; set; } = true;

    // A control in a disabled one is disabled too.
    [Parameter]
    public bool IsEnabled { get; set; } = true;

    // From 0, which can't be seen but keeps its place, to 1.
    [Parameter]
    public double Opacity { get; set; } = 1;

    // Whether touches go through the control and the ones in it, to what is behind it.
    [Parameter]
    public bool InputTransparent { get; set; }

    // The color of a Button, Toggle or TextField, in its own shape, and a rectangle behind any other control.
    [Parameter]
    public Color? BackgroundColor { get; set; }

    // Wins over BackgroundColor.
    [Parameter]
    public Brush? Background { get; set; }

    private protected void AddViewAttributes(RenderTreeBuilder builder)
    {
        builder.AddAttribute(FirstSequence, nameof(HorizontalOptions), HorizontalOptions?.ToString());
        builder.AddAttribute(FirstSequence + 1, nameof(VerticalOptions), VerticalOptions?.ToString());
        builder.AddAttribute(FirstSequence + 2, nameof(Margin), Margin.ToProtocol());
        builder.AddAttribute(FirstSequence + 3, nameof(WidthRequest), ProtocolValue.OfSize(WidthRequest));
        builder.AddAttribute(FirstSequence + 4, nameof(HeightRequest), ProtocolValue.OfSize(HeightRequest));
        builder.AddAttribute(FirstSequence + 5, nameof(MinimumWidthRequest), ProtocolValue.OfSize(MinimumWidthRequest));
        builder.AddAttribute(FirstSequence + 6, nameof(MinimumHeightRequest), ProtocolValue.OfSize(MinimumHeightRequest));
        builder.AddAttribute(FirstSequence + 7, nameof(IsVisible), ProtocolValue.UnlessTrue(IsVisible));
        builder.AddAttribute(FirstSequence + 8, nameof(IsEnabled), ProtocolValue.UnlessTrue(IsEnabled));
        builder.AddAttribute(FirstSequence + 9, nameof(Opacity), Opacity >= 1 || double.IsNaN(Opacity) ? null : ProtocolValue.Of(Math.Max(Opacity, 0)));
        builder.AddAttribute(FirstSequence + 10, nameof(InputTransparent), InputTransparent ? ProtocolValue.Of(true) : null);
        builder.AddAttribute(FirstSequence + 11, nameof(Background), Brush.ToProtocol(Background, BackgroundColor));
    }

    // For a control that shows text on its own background: the page's color, or one that can be read on the Background.
    private protected void AddTextColor(RenderTreeBuilder builder, Color? textColor = null)
    {
        builder.AddAttribute(FirstSequence + 12, "TextColor", (textColor ?? ReadableColor.On(Background, BackgroundColor))?.ToProtocol());
    }
}
