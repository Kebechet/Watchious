using Microsoft.AspNetCore.Components;

namespace Watchious.Core.Tests.Pages;

public abstract class GoldenPage : ComponentBase
{
    [Inject]
    protected GoldenState State { get; set; } = null!;

    protected override void OnInitialized()
    {
        State.RefreshAsync = () => InvokeAsync(StateHasChanged);
    }

    protected T AtStep<T>(params T[] values)
    {
        return values[State.Step];
    }
}
