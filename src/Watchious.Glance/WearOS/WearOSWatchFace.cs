using Android.App;
using Android.OS;
using Android.Runtime;

namespace Watchious.Glance.WearOS;

// The Java side has the watch's API: WatchiousWatchFace.java.
internal sealed class WearOSWatchFace(int formatVersion) : IWatchFaceBackend
{
    private const string JavaClass = "com/kebechet/watchious/glance/WatchiousWatchFace";

    // Wear OS 6 is the first that takes faces from apps, and it knows version 4 of the format. Each later one has its own Android too:
    // https://developer.android.com/training/wearables/wff
    public bool IsSupported => (int)Build.VERSION.SdkInt >= Math.Max(36, 32 + formatVersion);

    public Task<WatchFaceState> GetStateAsync()
    {
        return CallAsync("getState");
    }

    public Task InstallAsync()
    {
        return CallAsync("install");
    }

    public Task<WatchFaceState> ActivateAsync()
    {
        return CallAsync("activate");
    }

    private static async Task<WatchFaceState> CallAsync(string method)
    {
        var receiver = new AnswerReceiver();
        var type = JNIEnv.FindClass(JavaClass);
        try
        {
            var id = JNIEnv.GetStaticMethodID(type, method, "(Landroid/content/Context;Landroid/os/ResultReceiver;)V");
            JNIEnv.CallStaticVoidMethod(type, id, new JValue(Application.Context), new JValue(receiver));
        }
        finally
        {
            JNIEnv.DeleteGlobalRef(type);
        }

        return await receiver.Answer;
    }

    // Without a handler it gets the answer on the watch's thread that has it.
    private sealed class AnswerReceiver() : ResultReceiver(null)
    {
        private readonly TaskCompletionSource<WatchFaceState> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<WatchFaceState> Answer => _answer.Task;

        // The codes and the key are those of WatchiousWatchFace.java.
        protected override void OnReceiveResult(int resultCode, Bundle? resultData)
        {
            switch (resultCode)
            {
                case 0:
                    _answer.TrySetResult(WatchFaceState.NotInstalled);
                    break;
                case 1:
                    _answer.TrySetResult(WatchFaceState.Installed);
                    break;
                case 2:
                    _answer.TrySetResult(WatchFaceState.Active);
                    break;
                default:
                    _answer.TrySetException(new InvalidOperationException($"The watch refused the app's watch face: {resultData?.GetString("message")}"));
                    break;
            }
        }
    }
}
