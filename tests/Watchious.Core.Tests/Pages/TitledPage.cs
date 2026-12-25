using Microsoft.AspNetCore.Components;
using Watchious.Controls;

namespace Watchious.Core.Tests.Pages;

public sealed class TitledPageState
{
    public string Title { get; set; } = "";

    // The one that was created last.
    public TitledPage? Page { get; set; }
}

public sealed class TitledPage : PageBase
{
    [Inject]
    private TitledPageState State { get; set; } = null!;

    protected override void OnInitialized()
    {
        State.Page = this;
        Title = State.Title;
    }
}
