using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Core.Tests.Pages;

// Shows what a test gives it.
public sealed class FragmentPage : ComponentBase
{
    [Inject]
    public required RenderFragment Content { get; init; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.AddContent(0, Content);
    }
}
