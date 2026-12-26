using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Hosting;

namespace Watchious.Controls;

/// <summary>
/// Blazor's ErrorBoundary with watch controls (Blazor's own renders HTML): when a component inside throws, the content is
/// replaced by ErrorContent, or by a message with "Back" and "Retry".
/// </summary>
/// <remarks>
/// Every page is inside one, so an app needs its own only to keep the rest of a page. As in Blazor, an event handler belongs to
/// the component whose markup it is in: one written in the page fails the page, also when its button is inside the boundary.
/// Recover() shows the content again, created anew.
/// </remarks>
public class ErrorBoundary : ErrorBoundaryBase
{
    private bool _hasFailedAgain;
    private int _codeChanges;

    [Inject]
    private ErrorReporter Errors { get; set; } = default!;

    private protected virtual bool IsPage => false;

    /// <inheritdoc />
    protected override Task OnErrorAsync(Exception exception)
    {
        _hasFailedAgain |= CurrentException is not null;
        Errors.ReportFromBoundary(exception);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    // Hot Reload renders everything again, this boundary too: the changed code may be the one that failed.
    protected override void OnParametersSet()
    {
        if (_codeChanges != HotReload.Changes)
        {
            _codeChanges = HotReload.Changes;
            Recover();
        }
    }

    /// <inheritdoc />
    // For each failure Blazor draws the boundary empty and then with its error, but StateHasChanged does nothing while an earlier
    // one waits. So after several failures in one render the empty one comes last, and the error has to be drawn again.
    protected override void OnAfterRender(bool firstRender)
    {
        if (!_hasFailedAgain)
        {
            return;
        }
        _hasFailedAgain = false;
        StateHasChanged();
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (CurrentException is null)
        {
            builder.AddContent(0, ChildContent);
        }
        else if (ErrorContent is not null)
        {
            builder.AddContent(1, ErrorContent(CurrentException));
        }
        else if (IsPage)
        {
            builder.OpenComponent<ScrollView>(2);
            builder.AddComponentParameter(3, nameof(ScrollView.ChildContent), (RenderFragment)BuildErrorView);
            builder.CloseComponent();
        }
        else
        {
            BuildErrorView(builder);
        }
    }

    private void BuildErrorView(RenderTreeBuilder builder)
    {
        builder.OpenComponent<ErrorView>(0);
        builder.AddComponentParameter(1, nameof(ErrorView.Exception), CurrentException);
        builder.AddComponentParameter(2, nameof(ErrorView.OnRetry), EventCallback.Factory.Create(this, Recover));
        builder.CloseComponent();
    }
}

internal sealed class PageErrorBoundary : ErrorBoundary
{
    private bool _hadFailed;

    [Parameter]
    public Action? HasFailedChanged { get; set; }

    // The page is disposed, and its error shows until the user goes back or retries.
    public bool HasFailed => CurrentException is not null;

    private protected override bool IsPage => true;

    protected override void OnAfterRender(bool firstRender)
    {
        base.OnAfterRender(firstRender);
        if (HasFailed != _hadFailed)
        {
            _hadFailed = HasFailed;
            HasFailedChanged?.Invoke();
        }
    }

    public Task FailAsync(Exception exception)
    {
        return DispatchExceptionAsync(exception);
    }
}
