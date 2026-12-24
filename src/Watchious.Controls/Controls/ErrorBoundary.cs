using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Hosting;

namespace Watchious.Controls;

// Blazor's ErrorBoundary with watch controls (Blazor's own renders HTML): when a component inside throws, the content is
// replaced by ErrorContent, or by a message with "Back" and "Retry". Every page is inside one, so an app needs its own only
// to keep the rest of a page. As in Blazor, an event handler belongs to the component whose markup it is in: one written in
// the page fails the page, also when its button is inside the boundary. Recover() shows the content again, created anew.
public class ErrorBoundary : ErrorBoundaryBase
{
    [Inject]
    private ErrorReporter Errors { get; set; } = default!;

    private protected virtual bool IsPage => false;

    protected override Task OnErrorAsync(Exception exception)
    {
        Errors.ReportFromBoundary(exception);
        return Task.CompletedTask;
    }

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
    // The page is disposed, and its error shows until the user goes back or retries.
    public bool HasFailed => CurrentException is not null;

    private protected override bool IsPage => true;

    public Task FailAsync(Exception exception)
    {
        return DispatchExceptionAsync(exception);
    }
}
