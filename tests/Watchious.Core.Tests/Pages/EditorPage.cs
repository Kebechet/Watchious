using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Controls;

namespace Watchious.Core.Tests.Pages;

public sealed class EditorPageState
{
    public bool IsBackEnabled { get; set; } = true;

    // Answers whether the page stays.
    public Func<Task<bool>> OnBack { get; set; } = () => Task.FromResult(false);

    public int AskedCount { get; set; }

    // The one that was created last.
    public EditorPage? Page { get; set; }
}

// Asks the test what to do when the user goes back.
public sealed class EditorPage : PageBase
{
    [Inject]
    private EditorPageState State { get; set; } = null!;

    protected override void OnInitialized()
    {
        State.Page = this;
        IsBackEnabled = State.IsBackEnabled;
    }

    protected override Task<bool> OnBackButtonPressedAsync()
    {
        State.AskedCount++;
        return State.OnBack();
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<Label>(0);
        builder.AddComponentParameter(1, nameof(Label.ChildContent), (RenderFragment)(text => text.AddContent(0, $"Asked {State.AskedCount}")));
        builder.CloseComponent();
    }
}
