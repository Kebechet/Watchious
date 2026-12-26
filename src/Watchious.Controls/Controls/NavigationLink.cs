using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Navigation;

namespace Watchious.Controls;

/// <summary>A row that opens a page, with a chevron at its end.</summary>
/// <remarks>
/// <code>
/// &lt;NavigationLink Text="Units" Value="km" Route="@Routes.Units()" /&gt;
/// </code>
/// </remarks>
public sealed class NavigationLink : TextControl
{
    /// <summary>The text of the row.</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>What is set on the page that it opens, such as "km".</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>The page to open, such as Routes.Detail(id: 7).</summary>
    [Parameter, EditorRequired]
    public string Route { get; set; } = default!;

    /// <summary>Values for the page, next to the ones in the route (INavigation.GoToAsync).</summary>
    [Parameter]
    public IDictionary<string, object?>? Parameters { get; set; }

    [Inject]
    private INavigation Navigation { get; set; } = default!;

    /// <inheritdoc />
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
        return Parameters is null ? Navigation.GoToAsync(Route) : Navigation.GoToAsync(Route, Parameters);
    }
}
