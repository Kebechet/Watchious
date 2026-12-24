namespace Watchious.Hosts.WearOS.Essentials;

// An exception on a thread that C# started ends the process without Android's knowledge: Mono calls exit, and CoreCLR aborts
// as native code does. Given to Android's own handler, it becomes a crash with the C# exception, which Google Play lists.
internal sealed class WearOSCrashes : IDisposable
{
    public void Start()
    {
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
    }

    public void Dispose()
    {
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs args)
    {
        var thread = Java.Lang.Thread.CurrentThread()!;
        // .NET for Android has a handler of its own in front of Android's, which raises this event: for an exception that came
        // through Java, and for the one given to it here.
        var isHandledByAndroid = thread.GetStackTrace()!.Any(frame => frame.MethodName == "uncaughtException");
        var exception = args.ExceptionObject as Exception;
        if (exception is null || isHandledByAndroid)
        {
            return;
        }

        Java.Lang.Thread.DefaultUncaughtExceptionHandler?.UncaughtException(thread, Java.Lang.Throwable.FromException(exception));
    }
}
