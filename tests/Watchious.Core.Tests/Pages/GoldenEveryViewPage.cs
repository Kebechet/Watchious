using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Controls;

namespace Watchious.Core.Tests.Pages;

// The control that State.Control names, with all that every control has (View.cs), and then invisible. The controls on the edges of
// a Wear OS screen can only be invisible.
public sealed class GoldenEveryViewPage : GoldenPage
{
    public static readonly Dictionary<string, Type> Views = typeof(View).Assembly.GetExportedTypes()
        .Where(type => !type.IsAbstract && type.GetProperty(nameof(View.IsVisible)) is not null)
        .ToDictionary(type => type.Name)
        .Append(KeyValuePair.Create(nameof(NativeView), typeof(GoldenNativeView)))
        .Append(KeyValuePair.Create(HorizontalScrollView, typeof(ScrollView)))
        .ToDictionary();

    // What a ScrollView is for the watches when it scrolls to the side.
    private const string HorizontalScrollView = "HorizontalScrollView";

    private View? _view;

    protected override void OnInitialized()
    {
        State.RefreshAsync = () => InvokeAsync(() =>
        {
            StateHasChanged();
            if (State.Step == 0)
            {
                _ = _view?.ScrollIntoViewAsync();
            }
        });
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (State.Control == nameof(RadioButton))
        {
            builder.OpenComponent<RadioButtonGroup<string>>(34);
            builder.AddComponentParameter(35, nameof(RadioButtonGroup<string>.ChildContent), (RenderFragment)AddControl);
            builder.CloseComponent();
        }
        else
        {
            AddControl(builder);
        }
    }

    private void AddControl(RenderTreeBuilder builder)
    {
        var type = Views[State.Control];
        builder.OpenComponent(0, type);
        builder.AddComponentParameter(1, nameof(View.IsVisible), State.Step == 0);
        if (type.IsSubclassOf(typeof(View)))
        {
            AddOtherParameters(builder, type);
        }

        if (State.Control == HorizontalScrollView)
        {
            builder.AddComponentParameter(32, nameof(ScrollView.Orientation), ScrollOrientation.Horizontal);
        }
        else if (State.Control == nameof(DatePicker))
        {
            // Its own default is today, which the recording can't have.
            builder.AddComponentParameter(32, nameof(DatePicker.Date), new DateOnly(2026, 12, 27));
        }

        builder.AddComponentReferenceCapture(33, component => _view = component as View);
        builder.CloseComponent();
    }

    private static void AddOtherParameters(RenderTreeBuilder builder, Type type)
    {
        builder.AddComponentParameter(2, nameof(View.HorizontalOptions), LayoutOptions.Start);
        builder.AddComponentParameter(3, nameof(View.VerticalOptions), LayoutOptions.End);
        builder.AddComponentParameter(4, nameof(View.Margin), new Thickness(1, 2, 3, 4.5));
        builder.AddComponentParameter(5, nameof(View.WidthRequest), 60d);
        builder.AddComponentParameter(6, nameof(View.HeightRequest), 40.5);
        builder.AddComponentParameter(7, nameof(View.MinimumWidthRequest), 20d);
        builder.AddComponentParameter(8, nameof(View.MinimumHeightRequest), 10d);
        builder.AddComponentParameter(9, nameof(View.IsEnabled), false);
        builder.AddComponentParameter(10, nameof(View.Opacity), 0.5);
        builder.AddComponentParameter(11, nameof(View.InputTransparent), true);
        builder.AddComponentParameter(12, nameof(View.BackgroundColor), Colors.Teal);
        if (type.GetProperty(nameof(VStack.Padding)) is not null)
        {
            builder.AddComponentParameter(13, nameof(VStack.Padding), new Thickness(5));
        }

        builder.AddComponentParameter(14, nameof(View.Description), "Description");
        builder.AddComponentParameter(15, nameof(View.Hint), "Hint");
        builder.AddComponentParameter(16, nameof(View.IsHeading), true);
        builder.AddComponentParameter(17, nameof(View.IsAccessibilityHidden), true);
        builder.AddComponentParameter(18, nameof(View.AutomationId), "control");
        builder.AddComponentParameter(19, nameof(View.OnTapped), new EventCallback(null, () => { }));
        builder.AddComponentParameter(20, nameof(View.NumberOfTapsRequired), 2);
        builder.AddComponentParameter(21, nameof(View.OnLongPressed), new EventCallback(null, () => { }));
        builder.AddComponentParameter(22, nameof(View.OnSwiped), new EventCallback<SwipeDirection>(null, (SwipeDirection _) => { }));
        builder.AddComponentParameter(23, nameof(View.IsPrivate), true);
        builder.AddComponentParameter(24, nameof(View.Animation), Animation.Linear(0.2));
        builder.AddComponentParameter(25, nameof(View.Transition), Transition.Opacity);
        builder.AddComponentParameter(26, nameof(View.Scale), 1.5);
        builder.AddComponentParameter(27, nameof(View.Rotation), 10d);
        builder.AddComponentParameter(28, nameof(View.TranslationX), 3d);
        builder.AddComponentParameter(29, nameof(View.TranslationY), -4d);
        builder.AddComponentParameter(30, nameof(View.RepeatingAnimation), RepeatingAnimation.Pulse());
        builder.AddComponentParameter(31, nameof(View.IsPlaceholder), true);
    }
}
