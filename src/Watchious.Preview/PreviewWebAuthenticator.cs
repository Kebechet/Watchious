using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;
using Watchious.Navigation;

namespace Watchious.Preview;

// The computer's browser shows the page, and a small server of its own waits for the answer, at the same address in the preview and in
// live mode. An app's test has no browser: a dialog asks, and the code is made up.
internal sealed class PreviewWebAuthenticator(
    PreviewWatch watch, DialogService dialogs, ILogger logger, string server = PreviewWebAuthenticator.DefaultServer) : IWebAuthenticator
{
    private const string DefaultServer = "http://localhost:5291";

    // Every run of the app has its own authenticator, and all of them the same address.
    private static readonly SemaphoreSlim OneAtATime = new(1, 1);
    private static CancellationTokenSource? _waiting;

    private readonly Uri _callbackUrl = new($"{server}/signed-in");

    public Uri GetCallbackUrl(Uri? appleUrl = null)
    {
        return _callbackUrl;
    }

    public Task<WebAuthenticatorResult> AuthenticateAsync(WebAuthenticatorOptions options, CancellationToken cancellationToken = default)
    {
        PhoneSignInPage.ThrowIfOtherCallback(options.CallbackUrl, _callbackUrl);
        Link.ThrowIfNoWebPage(options.Url);
        if (watch.Platform == PreviewPlatform.WearOS)
        {
            PhoneSignInPage.ThrowIfWrong(options.Url, _callbackUrl);
        }

        return watch.OpenInBrowser is null ? AskAsync(options.Url, cancellationToken) : ShowAsync(options.Url, watch.OpenInBrowser, cancellationToken);
    }

    private async Task<WebAuthenticatorResult> AskAsync(Uri page, CancellationToken cancellationToken)
    {
        var signIn = new DialogButton("Sign in", DialogButtonRole.None);
        var isSigningIn = await dialogs.AskAsync("Sign in?", page.Host, signIn, "Cancel", cancellationToken);
        if (!isSigningIn)
        {
            throw new TaskCanceledException("The user closed the sign-in page.");
        }

        var state = QueryText.Read(page).GetValueOrDefault("state");
        var answer = new Dictionary<string, string> { ["code"] = "made-up-code" };
        if (state is not null)
        {
            answer["state"] = state;
        }

        return new WebAuthenticatorResult(QueryText.Append(_callbackUrl, answer));
    }

    private async Task<WebAuthenticatorResult> ShowAsync(Uri page, Action<Uri> openInBrowser, CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        // Whoever closed the browser's tab tries again, maybe after a reload of the preview's page.
        Interlocked.Exchange(ref _waiting, stop)?.Cancel();
        await OneAtATime.WaitAsync(stop.Token);
        try
        {
            var answer = new TaskCompletionSource<WebAuthenticatorResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var web = CreateServer(answer);
            await web.StartAsync(stop.Token);
            logger.LogInformation("The sign-in page is {Page}", page.AbsoluteUri);
            openInBrowser(page);
            var result = await answer.Task.WaitAsync(stop.Token);
            // Else the browser would show an error instead of the page below.
            await web.StopAsync(CancellationToken.None);
            return result;
        }
        finally
        {
            Interlocked.CompareExchange(ref _waiting, null, stop);
            OneAtATime.Release();
        }
    }

    private WebApplication CreateServer(TaskCompletionSource<WebAuthenticatorResult> answer)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls(server);
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        var web = builder.Build();
        web.UseLocalOnlyRequests();
        web.MapGet(_callbackUrl.AbsolutePath, (HttpContext context) =>
        {
            answer.TrySetResult(new WebAuthenticatorResult(new Uri(server + context.Request.Path + context.Request.QueryString)));
            return Results.Content("<!DOCTYPE html><title>Watchious preview</title><p>The app has the answer. You can close this tab.</p>", "text/html");
        });
        return web;
    }
}
