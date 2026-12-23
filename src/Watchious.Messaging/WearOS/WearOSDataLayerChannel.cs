using Android.App;
using Watchious.Essentials;
using Watchious.Messaging.Native;

namespace Watchious.Messaging.WearOS;

// The Wearable Data Layer through the module's Java API (platforms/WearOS/messaging).
internal sealed class WearOSDataLayerChannel : Java.Lang.Object, IDataLayerChannel, WatchiousDataLayer.IListener
{
    private readonly WatchiousDataLayer _dataLayer;
    private DataLayerPhoneMessaging? _messaging;

    private WearOSDataLayerChannel()
    {
        _dataLayer = new WatchiousDataLayer(Application.Context, this);
    }

    public static IPhoneMessaging CreateMessaging(PhoneInbox inbox, WatchEvents events)
    {
        var channel = new WearOSDataLayerChannel();
        var messaging = new DataLayerPhoneMessaging(channel, inbox, events, channel);
        channel._messaging = messaging;
        channel._dataLayer.Start();
        return messaging;
    }

    public Task<bool> IsPhoneConnectedAsync()
    {
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _dataLayer.IsPhoneReachable(new ResultCallback(result));
        return result.Task;
    }

    public Task<bool> IsPhoneAppInstalledAsync()
    {
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _dataLayer.IsPhoneAppInstalled(new ResultCallback(result));
        return result.Task;
    }

    public Task SendMessageAsync(string path, byte[] data)
    {
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _dataLayer.SendMessage(path, data, new CompletionCallback(result));
        return result.Task;
    }

    public Task PutDataItemAsync(string path, IReadOnlyDictionary<string, string> values)
    {
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _dataLayer.PutDataItem(path, new Dictionary<string, string>(values), new CompletionCallback(result));
        return result.Task;
    }

    public Task DeleteDataItemAsync(string uri, string? timestamp)
    {
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _dataLayer.DeleteDataItem(uri, timestamp, new CompletionCallback(result));
        return result.Task;
    }

    public Task PutFileAsync(string path, IReadOnlyDictionary<string, string> values, string filePath)
    {
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _dataLayer.PutFile(path, new Dictionary<string, string>(values), filePath, new CompletionCallback(result));
        return result.Task;
    }

    public Task SaveFileAsync(string uri, string filePath)
    {
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _dataLayer.SaveFile(uri, filePath, new CompletionCallback(result));
        return result.Task;
    }

    public void OnMessage(string id, string path, byte[] data, Java.Lang.IRunnable? onHandled)
    {
        _ = ReportHandledAsync(_messaging?.OnMessageAsync(id, path, data), onHandled);
    }

    public void OnDataItem(string uri, string path, IDictionary<string, string> values, Java.Lang.IRunnable? onHandled)
    {
        _ = ReportHandledAsync(_messaging?.OnDataItemAsync(uri, path, new Dictionary<string, string>(values)), onHandled);
    }

    public void OnReachabilityChanged(bool isReachable)
    {
        _messaging?.OnReachabilityChanged(isReachable);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _dataLayer.Stop();
            _messaging = null;
        }

        base.Dispose(disposing);
    }

    private static async Task ReportHandledAsync(Task? handling, Java.Lang.IRunnable? onHandled)
    {
        try
        {
            await (handling ?? Task.CompletedTask);
        }
        finally
        {
            onHandled?.Run();
        }
    }

    private sealed class ResultCallback(TaskCompletionSource<bool> completion) : Java.Lang.Object, WatchiousDataLayer.IResultCallback
    {
        public void OnResult(bool result)
        {
            completion.TrySetResult(result);
        }
    }

    private sealed class CompletionCallback(TaskCompletionSource result) : Java.Lang.Object, WatchiousDataLayer.ICallback
    {
        public void OnComplete(string? error)
        {
            if (error is null)
            {
                result.TrySetResult();
                return;
            }

            result.TrySetException(new InvalidOperationException(error));
        }
    }
}
