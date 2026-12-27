using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>What every control has, under the names of MAUI's View and VisualElement.</summary>
/// <remarks>
/// The controls on the edges of a Wear OS screen (the Wear namespace) have no place in the layout, and so aren't one. From the
/// outside in: the Margin, the size (a WidthRequest includes the Padding), the Background, the Padding and the control itself,
/// in the middle of a size that is larger than it. No size is larger than the space there is.
/// </remarks>
public abstract class View : ComponentBase, IDisposable
{
    // Behind the control's own attributes and before its content, as Blazor compares them in this order.
    private const int FirstSequence = 100;

    private protected const int ContentSequence = 200;

    private Motions? _motions;
    private ScrollRequests? _scrollRequests;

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

    /// <summary>How large the control is drawn, from its middle: 2 is twice its size.</summary>
    /// <remarks>Only how it looks and where it takes touches: it keeps its place, and what is around it stays where it is.</remarks>
    [Parameter]
    public double Scale { get; set; } = 1;

    /// <summary>How far the control is turned clockwise around its middle, in degrees. It keeps its place in the layout.</summary>
    [Parameter]
    public double Rotation { get; set; }

    /// <summary>
    /// How far to the right of its place the control is drawn, in points on watchOS and in dp on Wear OS. Its place stays empty.
    /// </summary>
    [Parameter]
    public double TranslationX { get; set; }

    /// <summary>
    /// How far below its place the control is drawn, in points on watchOS and in dp on Wear OS. Its place stays empty.
    /// </summary>
    [Parameter]
    public double TranslationY { get; set; }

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
    /// Whether the control only shows where something will be: grey shapes in place of its texts, icons and pictures, and of the
    /// ones in it, while the page loads.
    /// </summary>
    /// <remarks>
    /// A shape has the size of what it stands for, so give the control made-up content of about the right length. Nobody can tap
    /// it, and screen readers skip it, or say its Description if it has one:
    /// <code>
    /// &lt;Card Title="@(run?.Name ?? "Morning run")" Subtitle="@(run?.Distance ?? "10.0 km")" IsPlaceholder="@(run is null)" /&gt;
    /// </code>
    /// </remarks>
    [Parameter]
    public bool IsPlaceholder { get; set; }

    /// <summary>
    /// How the control gets to a new Opacity, Scale, Rotation, Translation, Background, TextColor or TintColor, and to a new
    /// Value of a ProgressView or Gauge.
    /// </summary>
    /// <remarks>
    /// All that changes at the same time moves together. Without one it changes at once.
    /// </remarks>
    [Parameter]
    public Animation? Animation { get; set; }

    /// <summary>What the control does again and again, such as a heart that beats, until it is null.</summary>
    [Parameter]
    public RepeatingAnimation? RepeatingAnimation { get; set; }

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

    /// <summary>Fades the control to another Opacity, always as fast.</summary>
    /// <param name="opacity">The new opacity, from 0 to 1. It stays until the page gives Opacity another value.</param>
    /// <param name="length">How long it takes, in milliseconds.</param>
    /// <returns><inheritdoc cref="ScaleToAsync(double, Animation)" path="/returns" /></returns>
    public Task<bool> FadeToAsync(double opacity, uint length = 250)
    {
        return FadeToAsync(opacity, LinearOf(length));
    }

    /// <summary>Fades the control to another Opacity.</summary>
    /// <param name="opacity">The new opacity, from 0 to 1. It stays until the page gives Opacity another value.</param>
    /// <param name="animation">How it gets there.</param>
    /// <returns><inheritdoc cref="ScaleToAsync(double, Animation)" path="/returns" /></returns>
    public Task<bool> FadeToAsync(double opacity, Animation animation)
    {
        return MoveToAsync(MotionKind.Opacity, (FiniteOr(Opacity, 1), 0), (opacity, 0), animation);
    }

    /// <summary>Draws the control larger or smaller, always as fast.</summary>
    /// <param name="scale">The new Scale. It stays until the page gives Scale another value.</param>
    /// <param name="length">How long it takes, in milliseconds.</param>
    /// <returns><inheritdoc cref="ScaleToAsync(double, Animation)" path="/returns" /></returns>
    public Task<bool> ScaleToAsync(double scale, uint length = 250)
    {
        return ScaleToAsync(scale, LinearOf(length));
    }

    /// <summary>Draws the control larger or smaller.</summary>
    /// <remarks>
    /// For a motion that happens once, after a tap or an answer. Get the control with @ref:
    /// <code>
    /// await _heart.ScaleToAsync(1.3, 100);
    /// await _heart.ScaleToAsync(1, Animation.Spring(0.4, bounce: 0.5));
    /// </code>
    /// With the watch's setting for less motion the control gets there at once, and the task takes as long as always.
    /// </remarks>
    /// <param name="scale">The new Scale. It stays until the page gives Scale another value.</param>
    /// <param name="animation">How it gets there.</param>
    /// <returns>
    /// A task that ends when the control is there, with false. As in MAUI it is true when something else came first: another
    /// motion of the same kind or a new value from the page. When the control is gone the task is canceled, so that a method that
    /// waits for it ends there.
    /// </returns>
    public Task<bool> ScaleToAsync(double scale, Animation animation)
    {
        return MoveToAsync(MotionKind.Scale, (FiniteOr(Scale, 1), 0), (scale, 0), animation);
    }

    /// <summary>Turns the control, always as fast.</summary>
    /// <param name="rotation">The new Rotation in degrees. It stays until the page gives Rotation another value.</param>
    /// <param name="length">How long it takes, in milliseconds.</param>
    /// <returns><inheritdoc cref="ScaleToAsync(double, Animation)" path="/returns" /></returns>
    public Task<bool> RotateToAsync(double rotation, uint length = 250)
    {
        return RotateToAsync(rotation, LinearOf(length));
    }

    /// <summary>Turns the control.</summary>
    /// <param name="rotation">The new Rotation in degrees. It stays until the page gives Rotation another value.</param>
    /// <param name="animation">How it gets there.</param>
    /// <returns><inheritdoc cref="ScaleToAsync(double, Animation)" path="/returns" /></returns>
    public Task<bool> RotateToAsync(double rotation, Animation animation)
    {
        return MoveToAsync(MotionKind.Rotation, (FiniteOr(Rotation, 0), 0), (rotation, 0), animation);
    }

    /// <summary>Moves the control away from its place, always as fast.</summary>
    /// <param name="x">The new TranslationX. It stays until the page gives TranslationX or TranslationY another value.</param>
    /// <param name="y">The new TranslationY.</param>
    /// <param name="length">How long it takes, in milliseconds.</param>
    /// <returns><inheritdoc cref="ScaleToAsync(double, Animation)" path="/returns" /></returns>
    public Task<bool> TranslateToAsync(double x, double y, uint length = 250)
    {
        return TranslateToAsync(x, y, LinearOf(length));
    }

    /// <summary>Moves the control away from its place.</summary>
    /// <param name="x">The new TranslationX. It stays until the page gives TranslationX or TranslationY another value.</param>
    /// <param name="y">The new TranslationY.</param>
    /// <param name="animation">How it gets there.</param>
    /// <returns><inheritdoc cref="ScaleToAsync(double, Animation)" path="/returns" /></returns>
    public Task<bool> TranslateToAsync(double x, double y, Animation animation)
    {
        return MoveToAsync(MotionKind.Translation, (FiniteOr(TranslationX, 0), FiniteOr(TranslationY, 0)), (x, y), animation);
    }

    /// <summary>
    /// Scrolls the List or ScrollView that the control is in, so that the control is on the screen. In a List it is the whole
    /// row.
    /// </summary>
    /// <remarks>
    /// Get the control with @ref:
    /// <code>
    /// &lt;Label @ref="_result" Style="TextStyle.Title"&gt;@_text&lt;/Label&gt;
    /// await _result.ScrollIntoViewAsync(ScrollToPosition.Start);
    /// </code>
    /// A row of a List has its number too (List.ScrollToAsync), and one of a Virtualize its item (Virtualize.ScrollToAsync).
    /// </remarks>
    /// <param name="position">Where on the screen it is then, as far as the content reaches.</param>
    /// <param name="isAnimated">Whether the user sees the way there. With the watch's setting for less motion nobody does.</param>
    /// <returns>
    /// A task that ends when it is there, or when the user or another request has taken over. On a page that is behind another
    /// one it waits until the page is back, and it is canceled when the control is gone.
    /// </returns>
    public Task ScrollIntoViewAsync(ScrollToPosition position = ScrollToPosition.MakeVisible, bool isAnimated = true)
    {
        _scrollRequests ??= new ScrollRequests();
        var completion = _scrollRequests.StartAsync(position.ToString(), isAnimated);
        if (_scrollRequests.IsWaiting)
        {
            StateHasChanged();
        }

        return completion;
    }

    void IDisposable.Dispose()
    {
        _motions?.Leave();
        _motions = Motions.Gone;
        _scrollRequests?.Leave();
        _scrollRequests = ScrollRequests.Gone;
        OnGone();
    }

    private protected virtual void OnGone()
    {
    }

    /// <inheritdoc />
    protected override void OnAfterRender(bool firstRender)
    {
        _motions?.OnShown();
    }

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
        var opacity = ShownValue(MotionKind.Opacity, FiniteOr(Opacity, 1)).X;
        builder.AddAttribute(FirstSequence + 9, nameof(Opacity), opacity >= 1 ? null : ProtocolValue.Of(Math.Max(opacity, 0)));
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

        builder.AddAttribute(FirstSequence + 24, "Transform", TransformToProtocol());
        builder.AddAttribute(FirstSequence + 25, "Motion", _motions?.ToProtocol());
        builder.AddAttribute(FirstSequence + 26, nameof(RepeatingAnimation), RepeatingAnimation?.ToProtocol());
        builder.AddAttribute(FirstSequence + 27, nameof(IsPlaceholder), IsPlaceholder ? ProtocolValue.Of(true) : null);
        if (_scrollRequests is not null && _scrollRequests.IsWaiting)
        {
            builder.AddAttribute(FirstSequence + 28, "ScrollIntoView", _scrollRequests.ToProtocol());
            builder.AddAttribute(FirstSequence + 29, "onscrolledintoview", EventCallback.Factory.Create<NativeEventArgs>(this, OnScrolledIntoView));
        }
    }

    // For a control that shows text on its own background: the page's color, or one that can be read on the Background.
    private protected void AddTextColor(RenderTreeBuilder builder, Color? textColor = null)
    {
        builder.AddAttribute(FirstSequence + 30, "TextColor", (textColor ?? ReadableColor.On(Background, BackgroundColor))?.ToProtocol());
    }

    private static Animation LinearOf(uint length)
    {
        return Animation.Linear(Math.Max(length, 1) / 1000.0);
    }

    private static double FiniteOr(double value, double other)
    {
        return double.IsFinite(value) ? value : other;
    }

    // "1.5 90 0 -10": the scale, the rotation and the translation. Null for a control as it is.
    private string? TransformToProtocol()
    {
        var scale = ShownValue(MotionKind.Scale, FiniteOr(Scale, 1)).X;
        var rotation = ShownValue(MotionKind.Rotation, FiniteOr(Rotation, 0)).X;
        var (x, y) = ShownValue(MotionKind.Translation, FiniteOr(TranslationX, 0), FiniteOr(TranslationY, 0));
        return (scale, rotation, x, y) == (1, 0, 0, 0) ? null : string.Create(CultureInfo.InvariantCulture, $"{scale} {rotation} {x} {y}");
    }

    private (double X, double Y) ShownValue(MotionKind kind, double x, double y = 0)
    {
        return _motions?.Value(kind, (x, y)) ?? (x, y);
    }

    private Task<bool> MoveToAsync(MotionKind kind, (double X, double Y) parameter, (double X, double Y) target, Animation animation)
    {
        ArgumentNullException.ThrowIfNull(animation);
        if (!double.IsFinite(target.X) || !double.IsFinite(target.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(target), target, $"A control's {kind} is a number.");
        }

        _motions ??= new Motions();
        var completion = _motions.StartAsync(kind, parameter, target, animation);
        if (!completion.IsCompleted)
        {
            StateHasChanged();
        }

        return completion;
    }

    private void OnScrolledIntoView(NativeEventArgs args)
    {
        _scrollRequests?.OnAnswer(args.Value);
    }

    private Task OnNativeSwipedAsync(NativeEventArgs args)
    {
        return Enum.TryParse<SwipeDirection>(args.Value, out var direction) ? OnSwiped.InvokeAsync(direction) : Task.CompletedTask;
    }
}
