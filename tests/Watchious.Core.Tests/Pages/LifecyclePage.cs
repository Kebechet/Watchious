using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Controls;
using Watchious.Navigation;

namespace Watchious.Core.Tests.Pages;

// Shows what LifecycleScript.Data was when it appeared, and records its calls as "<Name> <call>".
public sealed class LifecyclePage : PageBase, IDisposable
{
    private string? _shown;

    [Parameter]
    public string Name { get; set; } = "root";

    [Inject]
    public required LifecycleScript Script { get; init; }

    [Inject]
    public required INavigation Navigation { get; init; }

    public void Dispose()
    {
        Script.Calls.Add($"{Name} disposed");
    }

    protected override void OnInitialized()
    {
        Script.Calls.Add($"{Name} initialized");
    }

    protected override void OnAppearing()
    {
        Script.Calls.Add($"{Name} appearing");
        _shown = Script.Data;
    }

    protected override async Task OnAppearingAsync()
    {
        await Script.RunAsync($"{Name} appearing");
        _shown = Script.Data;
    }

    protected override void OnDisappearing()
    {
        Script.Calls.Add($"{Name} disappearing");
    }

    protected override Task OnDisappearingAsync()
    {
        return Script.RunAsync($"{Name} disappearing");
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        Script.Calls.Add($"{Name} rendered");
        builder.OpenComponent<Label>(0);
        builder.AddComponentParameter(1, nameof(Label.ChildContent), (RenderFragment)(content => content.AddContent(0, _shown)));
        builder.CloseComponent();
        builder.OpenComponent<Button>(2);
        builder.AddComponentParameter(3, nameof(Button.Text), "Open");
        builder.AddComponentParameter(4, nameof(Button.OnClick), EventCallback.Factory.Create(this, () => Navigation.GoToAsync("/page/detail")));
        builder.CloseComponent();
        builder.OpenComponent<Button>(5);
        builder.AddComponentParameter(6, nameof(Button.Text), "Fail");
        builder.AddComponentParameter(7, nameof(Button.OnClick), EventCallback.Factory.Create(this, () => throw new InvalidOperationException("The page failed.")));
        builder.CloseComponent();
    }
}

public sealed class LifecycleScript
{
    public List<string> Calls { get; } = [];

    // What the pages do in a call, by "<Name> <call>".
    public Dictionary<string, Func<Task>> Actions { get; } = [];

    public string Data { get; set; } = "old";

    // The calls since the last time.
    public List<string> TakeCalls(bool withRendering = false)
    {
        var calls = Calls.Where(call => withRendering || !call.EndsWith("rendered", StringComparison.Ordinal)).ToList();
        Calls.Clear();
        return calls;
    }

    public Task RunAsync(string call)
    {
        return Actions.TryGetValue(call, out var action) ? action() : Task.CompletedTask;
    }
}
