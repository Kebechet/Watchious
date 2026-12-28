using Android.App;
using Android.Content;
using Android.OS;
using Android.Runtime;
using AndroidX.Credentials;
using Java.Util.Concurrent;
using CredentialManagerCallback = AndroidX.Credentials.ICredentialManagerCallback;
using Object = Java.Lang.Object;

namespace Watchious.DeviceTests;

// Stands in for Android's Credential Manager, which has nothing to show without an account and a website.
internal sealed class FakeCredentials : Object, AndroidX.Credentials.ICredentialManager
{
    // What the user chooses, or an exception of AndroidX. Without one the watch's screen stays open.
    public IJavaObject? Answer { get; set; }

    public GetCredentialRequest? Request { get; private set; }

    public Context? Context { get; private set; }

    public CancellationSignal? Signal { get; private set; }

    public ClearCredentialStateRequest? ClearRequest { get; private set; }

    public void GetCredentialAsync(
        Context context, GetCredentialRequest request, CancellationSignal? cancellationSignal, IExecutor executor, CredentialManagerCallback callback)
    {
        Context = context;
        Request = request;
        Signal = cancellationSignal;
        if (Answer is not null)
        {
            Reply(executor, callback);
        }
    }

    public void ClearCredentialStateAsync(
        ClearCredentialStateRequest request, CancellationSignal? cancellationSignal, IExecutor executor, CredentialManagerCallback callback)
    {
        ClearRequest = request;
        Signal = cancellationSignal;
        Reply(executor, callback);
    }

    public void CreateCredentialAsync(
        Context context, CreateCredentialRequest request, CancellationSignal? cancellationSignal, IExecutor executor, CredentialManagerCallback callback)
    {
        throw new NotSupportedException();
    }

    public PendingIntent CreateSettingsPendingIntent()
    {
        throw new NotSupportedException();
    }

    public void GetCredentialAsync(
        Context context, PrepareGetCredentialResponse.PendingGetCredentialHandle pendingGetCredentialHandle, CancellationSignal? cancellationSignal,
        IExecutor executor, CredentialManagerCallback callback)
    {
        throw new NotSupportedException();
    }

    public void PrepareGetCredentialAsync(
        GetCredentialRequest request, CancellationSignal? cancellationSignal, IExecutor executor, CredentialManagerCallback callback)
    {
        throw new NotSupportedException();
    }

    private void Reply(IExecutor executor, CredentialManagerCallback callback)
    {
        var answer = Answer is null ? null : Object.GetObject<Object>(Answer.Handle, JniHandleOwnership.DoNotTransfer);
        var isError = Answer is Java.Lang.Throwable;
        executor.Execute(new Java.Lang.Runnable(() =>
        {
            if (isError)
            {
                callback.OnError(answer!);
                return;
            }

            callback.OnResult(answer);
        }));
    }
}
