using Android.Content;
using AndroidX.Wear.Phone.Interactions.Authentication;
using AndroidX.Wear.Utils;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// Google's RemoteAuthClient: the watch's companion app opens the page in the phone's browser and brings the answer back.
internal sealed class WearOSWebAuthenticator(Context context) : IWebAuthenticator
{
    public Uri GetCallbackUrl(Uri? appleUrl = null)
    {
        var prefix = WearTypeHelper.IsChinaBuild(context) ? OAuthRequest.WearRedirectUrlPrefixCn : OAuthRequest.WearRedirectUrlPrefix;
        return new Uri(prefix + context.PackageName);
    }

    public async Task<WebAuthenticatorResult> AuthenticateAsync(WebAuthenticatorOptions options, CancellationToken cancellationToken = default)
    {
        var callbackUrl = GetCallbackUrl();
        PhoneSignInPage.ThrowIfOtherCallback(options.CallbackUrl, callbackUrl);
        PhoneSignInPage.ThrowIfWrong(options.Url, callbackUrl);

        using var request = new OAuthRequest.Builder(context).SetAuthProviderUrl(Android.Net.Uri.Parse(options.Url.AbsoluteUri)!).Build();
        // Not disposed, as the companion app may still answer after the app stopped waiting.
        var answer = new Answer();
        var client = RemoteAuthClient.Create(context);
        await RunOnMainThreadAsync(() => Send(client, request, answer));
        try
        {
            return await answer.Task.WaitAsync(cancellationToken);
        }
        finally
        {
            await RunOnMainThreadAsync(client.Close);
        }
    }

    private void Send(RemoteAuthClient client, OAuthRequest request, Answer answer)
    {
        try
        {
            client.SendAuthorizationRequest(request, context.MainExecutor!, answer);
        }
        // The watch has no such service.
        catch (Java.Lang.RuntimeException)
        {
            answer.OnAuthorizationError(request, RemoteAuthClient.ErrorUnsupported);
        }
    }

    private Task RunOnMainThreadAsync(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        context.MainExecutor!.Execute(new Java.Lang.Runnable(() =>
        {
            action();
            completion.SetResult();
        }));
        return completion.Task;
    }

    internal sealed class Answer : RemoteAuthClient.Callback
    {
        private readonly TaskCompletionSource<WebAuthenticatorResult> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<WebAuthenticatorResult> Task => _completion.Task;

        public override void OnAuthorizationResponse(OAuthRequest request, OAuthResponse response)
        {
            var address = response.ResponseUrl?.ToString();
            if (address is null)
            {
                _completion.TrySetException(new InvalidOperationException("The phone answered without the address where the sign-in ended."));
                return;
            }

            _completion.TrySetResult(new WebAuthenticatorResult(new Uri(address)));
        }

        public override void OnAuthorizationError(OAuthRequest request, int errorCode)
        {
            _completion.TrySetException(errorCode == RemoteAuthClient.ErrorPhoneUnavailable
                ? new PhoneUnavailableException("The sign-in page opens on the phone, and none is near.")
                : new FeatureNotSupportedException("This watch or its phone can't show a sign-in page."));
        }
    }
}
