using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>What every control has, under the names of MAUI's View and VisualElement.</summary>
/// <remarks>
/// The controls on the edges of a Wear OS screen (the Wear namespace) have no place in the layout, and so aren't one. From the
/// outside in: the Margin, the size (a WidthRequest includes the Padding), the Background, the Padding and the control itself,
/// in the middle of a size that is larger than it. No size is larger than the space there is.
/// </remarks>
public abstract class View : ComponentBase
{
    // Behind the control's own attributes and before its content, as Blazor compares them in this order.
    private const int FirstSequence = 100;

    private protected const int ContentSequence = 200;

    private protected View()
    {
    }

    /// <summary>
    /// Where the control sits across the width that its parent gives it. Without a value it stays where Watchious puts it.
    /// </summary>
    [Parameter]
    public LayoutOptions? HorizontalOptions { get; set; }

    /// <summary>
    /// Where the control sits in the height that its parent gives it. Without a value it stays where Watchious puts it.
    /// </summary>
    [Parameter]
    public LayoutOptions? VerticalOptions { get; set; }

    /// <summary>The space around the control, outside its background.</summary>
    [Parameter]
    public Thickness Margin { get; set; }

    /// <summary>The width, in points on watchOS and in dp on Wear OS. No wider than the space there is.</summary>
    [Parameter]
    public double? WidthRequest { get; set; }

    /// <summary>The height, in points on watchOS and in dp on Wear OS. No higher than the space there is.</summary>
    [Parameter]
    public double? HeightRequest { get; set; }

    /// <summary>The width the control has at least, in points on watchOS and in dp on Wear OS.</summary>
    [Parameter]
    public double? MinimumWidthRequest { get; set; }

    /// <summary>The height the control has at least, in points on watchOS and in dp on Wear OS.</summary>
    [Parameter]
    public double? MinimumHeightRequest { get; set; }

    /// <summary>Whether the control is there. Without it the control and its place are gone from the screen.</summary>
    /// <remarks>Unlike with @if, the components in it stay, with their fields.</remarks>
    [Parameter]
    public bool IsVisible { get; set; } = true;

    /// <summary>Whether the user can use the control. A control in a disabled one is disabled too.</summary>
    [Parameter]
    public bool IsEnabled { get; set; } = true;

    /// <summary>How much of the control can be seen: from 0, which can't be seen but keeps its place, to 1.</summary>
    [Parameter]
    public double Opacity { get; set; } = 1;

    /// <summary>Whether touches go through the control and the ones in it, to what is behind it.</summary>
    [Parameter]
    public bool InputTransparent { get; set; }

    /// <summary>
    /// The color behind the control: of a Button, Toggle, TextField or Editor, in its own shape, and a rectangle behind any
    /// other control.
    /// </summary>
    [Parameter]
    public Color? BackgroundColor { get; set; }

    /// <summary>What is behind the control, such as a gradient. Wins over BackgroundColor.</summary>
    [Parameter]
    public Brush? Background { get; set; }

    /// <summary>
    /// What VoiceOver and TalkBack say for the control, instead of its text. On a stack it stands for all that is in it, unless
    /// some of that can be used: then it names the group.
    /// </summary>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>What using the control does, said after its name: "Starts a new workout".</summary>
    [Parameter]
    public string? Hint { get; set; }

    /// <summary>
    /// Whether the control is a heading, as screen readers can jump from heading to heading. Without a value only a Label with
    /// the style of a title is one.
    /// </summary>
    [Parameter]
    public bool? IsHeading { get; set; }

    /// <summary>
    /// Whether screen readers skip the control and the ones in it, as it only decorates the page or repeats what is next to it.
    /// </summary>
    [Parameter]
    public bool IsAccessibilityHidden { get; set; }

    /// <summary>What UI tests find the control by. Nobody sees or hears it.</summary>
    [Parameter]
    public string? AutomationId { get; set; }

    /// <summary>
    /// Whether the control is hidden while the screen is dimmed, where others can see it: a message, a health value, a balance.
    /// On a stack it covers all that is in it.
    /// </summary>
    [Parameter]
    public bool IsPrivate { get; set; }

    /// <summary>
    /// How the control gets to a new Opacity, Background, TextColor or TintColor, and to a new Value of a ProgressView or
    /// Gauge.
    /// </summary>
    /// <remarks>
    /// All that changes at the same time moves together. Without one it changes at once.
    /// </remarks>
    [Parameter]
    public Animation? Animation { get; set; }

    /// <summary>
    /// How the control comes and goes, in the time of its Animation or else of Animation.Default. In a @foreach it needs a
    /// @key, as Blazor takes a row in the middle for the last one otherwise.
    /// </summary>
    [Parameter]
    public Transition Transition { get; set; }

    /// <summary>
    /// The user tapped the control, anywhere on it, also between what is in a stack. What takes taps itself keeps them, such as
    /// a Button in it.
    /// </summary>
    [Parameter]
    public EventCallback OnTapped { get; set; }

    /// <summary>How many taps OnTapped takes: 2 for a double tap.</summary>
    [Parameter]
    public int NumberOfTapsRequired { get; set; } = 1;

    /// <summary>The user pressed the control for half a second. On a Button that is no click then.</summary>
    [Parameter]
    public EventCallback OnLongPressed { get; set; }

    /// <summary>The user swiped over the control: once for each swipe, when the finger lifts.</summary>
    /// <remarks>
    /// Those that the page uses itself don't come here: up and down where it scrolls, the ones that turn the tabs of a TabView,
    /// and the one that goes back.
    /// </remarks>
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
