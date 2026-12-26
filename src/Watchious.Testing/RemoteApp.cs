namespace Watchious.Testing;

// The app that a RemoteWatch starts: a WearOSApp or a WatchOSApp. A class of your own can start one in another way, such as on another
// computer's simulator.
public abstract class RemoteApp
{
    // Whether the app reaches this computer by its address in the network only, as from a real Apple Watch.
    protected internal virtual bool IsOnNetwork => false;

    // Starts a Debug build of the app, anew when it runs already, with the address that it has to call: in the intent extra
    // watchious_inspector on Wear OS, and in the launch argument --watchious-inspector=<url> on an Apple Watch.
    protected internal abstract Task StartAsync(Uri inspectorUrl, CancellationToken cancellationToken);

    protected internal abstract Task StopAsync();

    // A PNG file of what the screen shows, for RemoteWatch.TakeScreenshotAsync.
    protected internal virtual Task<byte[]> TakeScreenshotAsync(CancellationToken cancellationToken)
    {
        throw new NotSupportedException($"{GetType().Name} doesn't take screenshots: override its {nameof(TakeScreenshotAsync)}.");
    }
}
