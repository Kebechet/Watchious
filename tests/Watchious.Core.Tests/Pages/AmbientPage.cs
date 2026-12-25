using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Controls;

namespace Watchious.Core.Tests.Pages;

public sealed class AmbientPage : ComponentBase
{
    [CascadingParameter(Name = "IsAmbient")]
    public bool IsAmbient { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<Label>(0);
        builder.AddComponentParameter(1, nameof(Label.ChildContent), (RenderFragment)(content => content.AddContent(0, IsAmbient ? "Dimmed" : "Lit")));
        builder.CloseComponent();
    }
}
