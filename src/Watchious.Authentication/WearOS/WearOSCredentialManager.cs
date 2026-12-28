using Android.App;
using Android.OS;
using Android.Runtime;
using AndroidX.Core.Content;
using AndroidX.Credentials;
using AndroidX.Credentials.Exceptions;
using Google.Android.Libraries.Identity.GoogleId;
using Watchious.Essentials;
using Object = Java.Lang.Object;
using OperationCanceledException = System.OperationCanceledException;

namespace Watchious.Authentication.WearOS;

// AndroidX's library asks Android's own Credential Manager on a watch that has one, and Google Play services on the others.
internal sealed class WearOSCredentialManager(IAppActivity screen, Func<AndroidX.Credentials.ICredentialManager> createManager) : ICredentialManager
{
    private readonly Lazy<AndroidX.Credentials.ICredentialManager> _manager = new(createManager);

    public WearOSCredentialManager(IAppActivity screen)
        : this(screen, () => CredentialManager.Create(Application.Context))
    {
    }

    public bool IsSupported => true;

    public async Task<CredentialAnswer> GetCredentialAsync(GetCredentialOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.ThrowIfEmpty();
        cancellationToken.ThrowIfCancellationRequested();
        var activity = screen.Activity as Activity
            ?? throw new InvalidOperationException("The app isn't on the screen, so the watch can't ask the user.");
        try
        {
            var response = await AskAsync(
                (signal, callback) => _manager.Value.GetCredentialAsync(
                    activity, CreateRequest(options), signal, ContextCompat.GetMainExecutor(activity)!, callback),
                cancellationToken);
            return new CredentialAnswer(CredentialStatus.Chosen, ToSavedCredential(((GetCredentialResponse)response!).Credential));
        }
        catch (GetCredentialCancellationException)
        {
            return new CredentialAnswer(CredentialStatus.Cancelled);
        }
        catch (NoCredentialException)
        {
            return new CredentialAnswer(CredentialStatus.NothingSaved);
        }
        catch (GetCredentialException exception) when (exception is GetCredentialProviderConfigurationException or GetCredentialUnsupportedException)
        {
            throw CreateNotSupported(exception);
        }
        catch (GetCredentialException exception)
        {
            throw CreateFailure(exception);
        }
    }

    public async Task ClearCredentialStateAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await AskAsync(
                (signal, callback) => _manager.Value.ClearCredentialStateAsync(
                    new ClearCredentialStateRequest(), signal, ContextCompat.GetMainExecutor(Application.Context)!, callback),
                cancellationToken);
        }
        catch (ClearCredentialException exception) when (exception is ClearCredentialProviderConfigurationException or ClearCredentialUnsupportedException)
        {
            throw CreateNotSupported(exception);
        }
        catch (ClearCredentialException exception)
        {
            throw CreateFailure(exception);
        }
    }

    private static GetCredentialRequest CreateRequest(GetCredentialOptions options)
    {
        var request = new GetCredentialRequest.Builder();
        if (options.IncludePasswords)
        {
            request.AddCredentialOption(new GetPasswordOption([], options.IsAutoSelectEnabled));
        }

        if (!string.IsNullOrEmpty(options.PasskeyRequestJson))
        {
            request.AddCredentialOption(new GetPublicKeyCredentialOption(options.PasskeyRequestJson));
        }

        if (!string.IsNullOrEmpty(options.GoogleServerClientId))
        {
            request.AddCredentialOption(new GetGoogleIdOption.Builder()
                .SetServerClientId(options.GoogleServerClientId)
                .SetNonce(options.GoogleNonce)
                .SetFilterByAuthorizedAccounts(options.OnlyAuthorizedGoogleAccounts)
                .SetAutoSelectEnabled(options.IsAutoSelectEnabled)
                .Build());
        }

        return request.Build();
    }

    private static SavedCredential ToSavedCredential(Credential credential)
    {
        switch (credential.Type)
        {
            case AndroidX.Credentials.PasswordCredential.TypePasswordCredential:
                var password = (AndroidX.Credentials.PasswordCredential)credential;
                return new PasswordCredential(password.Id, password.Password);
            case PublicKeyCredential.TypePublicKeyCredential:
                return new PasskeyCredential(((PublicKeyCredential)credential).AuthenticationResponseJson);
            case GoogleIdTokenCredential.TypeGoogleIdTokenCredential:
                var account = GoogleIdTokenCredential.CreateFrom(credential.Data);
                return new GoogleCredential(account.IdToken)
                {
                    Email = account.Id,
                    Name = account.DisplayName,
                    GivenName = account.GivenName,
                    FamilyName = account.FamilyName,
                    Picture = account.ProfilePictureUri is null ? null : new Uri(account.ProfilePictureUri.ToString()!),
                };
            default:
                throw new InvalidOperationException($"The watch answered with a credential of another kind: {credential.Type}.");
        }
    }

    private static async Task<Object?> AskAsync(Action<CancellationSignal, ICredentialManagerCallback> ask, CancellationToken cancellationToken)
    {
        // Android may still call or read them after the answer, so nobody disposes them.
        var signal = new CancellationSignal();
        var callback = new Callback();
        ask(signal, callback);
        try
        {
            // Android tells nothing once the signal is cancelled.
            return await callback.Answer.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            signal.Cancel();
            throw;
        }
    }

    private static FeatureNotSupportedException CreateNotSupported(Java.Lang.Throwable exception)
    {
        return new FeatureNotSupportedException($"This watch has no provider of credentials: {exception.LocalizedMessage}");
    }

    private static InvalidOperationException CreateFailure(Java.Lang.Throwable exception)
    {
        return new InvalidOperationException($"The Credential Manager failed ({exception.GetType().Name}): {exception.LocalizedMessage}", exception);
    }

    private sealed class Callback : Object, ICredentialManagerCallback
    {
        private readonly TaskCompletionSource<Object?> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<Object?> Answer => _answer.Task;

        public void OnResult(Object? result)
        {
            _answer.TrySetResult(result);
        }

        public void OnError(Object e)
        {
            _answer.TrySetException(e.JavaCast<Java.Lang.Exception>()!);
        }
    }
}
