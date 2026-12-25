using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Essentials;
using Watchious.Hosting;
using Watchious.Navigation;

namespace Watchious.Controls;

// What an ErrorBoundary shows by default. The buttons come before the stack trace, which is several screens long.
internal sealed class ErrorView : ComponentBase
{
    [Parameter]
    public Exception? Exception { get; set; }

    [Parameter]
    public EventCallback OnRetry { get; set; }

    [Inject]
    private INavigation Navigation { get; set; } = default!;

    [Inject]
    private PlatformBuild Build { get; set; } = default!;

    [Inject]
    private WatchiousTexts Texts { get; set; } = default!;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<VStack>(0);
        builder.AddComponentParameter(1, nameof(VStack.Spacing), 8d);
        builder.AddComponentParameter(2, nameof(VStack.ChildContent), (RenderFragment)BuildContent);
        builder.CloseComponent();
    }

    private void BuildContent(RenderTreeBuilder builder)
    {
        BuildLabel(builder, 0, TextStyle.Headline, Texts.Error);
        if (Build.IsDebug && Exception is not null)
        {
            BuildLabel(builder, 1, TextStyle.Caption, Exception.Message);
        }

        if (Navigation.CanGoBack)
        {
            BuildButton(builder, 2, Texts.Back, EventCallback.Factory.Create(this, Navigation.GoBackAsync));
        }

        BuildButton(builder, 3, Texts.Retry, OnRetry);
        if (Build.IsDebug && Exception is not null)
        {
            BuildLabel(builder, 4, TextStyle.Caption, Exception.ToString());
        }
    }

    private static void BuildLabel(RenderTreeBuilder builder, int region, TextStyle style, string text)
    {
        builder.OpenRegion(region);
        builder.OpenComponent<Label>(0);
        builder.AddComponentParameter(1, nameof(Label.Style), style);
        builder.AddComponentParameter(2, nameof(Label.ChildContent), (RenderFragment)(content => content.AddContent(0, text)));
        builder.CloseComponent();
        builder.CloseRegion();
    }

    private static void BuildButton(RenderTreeBuilder builder, int region, string text, EventCallback onClick)
    {
        builder.OpenRegion(region);
        builder.OpenComponent<Button>(0);
        builder.AddComponentParameter(1, nameof(Button.Text), text);
        builder.AddComponentParameter(2, nameof(Button.OnClick), onClick);
        builder.CloseComponent();
        builder.CloseRegion();
    }
}
