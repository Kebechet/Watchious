using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Navigation;

namespace Watchious.Controls;

// A row that opens a page, with a chevron at its end: <NavigationLink Text="Units" Value="km" Route="@Routes.Units()" />.
public sealed class NavigationLink : TextControl
{
    [Parameter]
    public string? Text { get; set; }

    // What is set on the page that it opens.
    [Parameter]
    public string? Value { get; set; }

    [Parameter, EditorRequired]
    public string Route { get; set; } = default!;

    [Inject]
    private INavigation Navigation { get; set; } = default!;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(NavigationLink));
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, nameof(Value), Value);
        builder.AddAttribute(3, "onclick", EventCallback.Factory.Create(this, OpenPageAsync));
        AddViewAttributes(builder);
        AddTextAttributes(builder);
        builder.CloseElement();
    }

    private Task OpenPageAsync()
    {
        return Navigation.GoToAsync(Route);
    }
}
