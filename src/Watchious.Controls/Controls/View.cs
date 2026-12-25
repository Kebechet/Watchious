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

    // The color of a Button, Toggle, TextField or Editor, in its own shape, and a rectangle behind any other control.
    [Parameter]
    public Color? BackgroundColor { get; set; }

    // Wins over BackgroundColor.
    [Parameter]
    public Brush? Background { get; set; }

    // What VoiceOver and TalkBack say for the control, instead of its text. On a stack it stands for all that is in it, unless some of
    // that can be used: then it names the group.
    [Parameter]
    public string? Description { get; set; }

    // What using the control does, said after its name: "Starts a new workout".
    [Parameter]
    public string? Hint { get; set; }

    // Screen readers can jump from heading to heading. Without a value only a Label with the style of a title is one.
    [Parameter]
    public bool? IsHeading { get; set; }

    // Whether screen readers skip the control and the ones in it, as it only decorates the page or repeats what is next to it.
    [Parameter]
    public bool IsAccessibilityHidden { get; set; }

    // What UI tests find the control by. Nobody sees or hears it.
    [Parameter]
    public string? AutomationId { get; set; }

    // Hidden while the screen is dimmed, where others can see it: a message, a health value, a balance. On a stack it covers all that is
    // in it.
    [Parameter]
    public bool IsPrivate { get; set; }

    // How the control gets to a new Opacity, Background, TextColor or TintColor, and to a new Value of a ProgressView or Gauge. All that
    // changes at the same time moves together. Without one it changes at once.
    [Parameter]
    public Animation? Animation { get; set; }

    // How the control comes and goes, in the time of its Animation or else of Animation.Default. In a @foreach it needs a @key, as Blazor
    // takes a row in the middle for the last one otherwise.
    [Parameter]
    public Transition Transition { get; set; }

    // A tap anywhere on the control, also between what is in a stack. What takes taps itself keeps them, such as a Button in it.
    [Parameter]
    public EventCallback OnTapped { get; set; }

    // 2 for a double tap.
    [Parameter]
    public int NumberOfTapsRequired { get; set; } = 1;

    // The finger stays for half a second. On a Button that is no click then.
    [Parameter]
    public EventCallback OnLongPressed { get; set; }

    // One swipe, when the finger lifts. Those that the page uses itself don't come here: up and down where it scrolls, the ones that turn
    // the tabs of a TabView, and the one that goes back.
    [Parameter]
    public EventCallback<SwipeDirection> OnSwiped { get; set; }

    private protected virtual bool IsHeadingByDefault => false;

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
        builder.AddAttribute(FirstSequence + 12, nameof(Description), ProtocolValue.UnlessEmpty(Description));
        builder.AddAttribute(FirstSequence + 13, nameof(Hint), ProtocolValue.UnlessEmpty(Hint));
        builder.AddAttribute(FirstSequence + 14, nameof(IsHeading), IsHeading ?? IsHeadingByDefault ? ProtocolValue.Of(true) : null);
        builder.AddAttribute(FirstSequence + 15, nameof(IsAccessibilityHidden), IsAccessibilityHidden ? ProtocolValue.Of(true) : null);
        builder.AddAttribute(FirstSequence + 16, nameof(AutomationId), ProtocolValue.UnlessEmpty(AutomationId));
        builder.AddAttribute(FirstSequence + 17, nameof(IsPrivate), IsPrivate ? ProtocolValue.Of(true) : null);
        builder.AddAttribute(FirstSequence + 18, nameof(Animation), Animation?.ToProtocol());
        builder.AddAttribute(FirstSequence + 19, nameof(Transition), Transition == Transition.None ? null : Transition.ToString());
        builder.AddAttribute(FirstSequence + 20, "ontapped", OnTapped);
        builder.AddAttribute(FirstSequence + 21, nameof(NumberOfTapsRequired), OnTapped.HasDelegate && NumberOfTapsRequired > 1 ? ProtocolValue.Of(NumberOfTapsRequired) : null);
        builder.AddAttribute(FirstSequence + 22, "onlongpressed", OnLongPressed);
        if (OnSwiped.HasDelegate)
        {
            builder.AddAttribute(FirstSequence + 23, "onswiped", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeSwipedAsync));
        }
    }

    // For a control that shows text on its own background: the page's color, or one that can be read on the Background.
    private protected void AddTextColor(RenderTreeBuilder builder, Color? textColor = null)
    {
        builder.AddAttribute(FirstSequence + 24, "TextColor", (textColor ?? ReadableColor.On(Background, BackgroundColor))?.ToProtocol());
    }

    private Task OnNativeSwipedAsync(NativeEventArgs args)
    {
        return Enum.TryParse<SwipeDirection>(args.Value, out var direction) ? OnSwiped.InvokeAsync(direction) : Task.CompletedTask;
    }
}
