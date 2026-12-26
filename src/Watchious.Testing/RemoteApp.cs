namespace Watchious.Testing;

/// <summary>
/// The app that a RemoteWatch starts: a WearOSApp or a WatchOSApp. A class of your own can start one in another way, such as on
/// another computer's simulator.
/// </summary>
public abstract class RemoteApp
{
    /// <summary>Whether the app reaches this computer by its address in the network only, as from a real Apple Watch.</summary>
    protected internal virtual bool IsOnNetwork => false;

    /// <summary>
    /// Starts a Debug build of the app, anew when it runs already, with the address that it has to call: in the intent extra
    /// watchious_inspector on Wear OS, and in the launch argument --watchious-inspector=&lt;url&gt; on an Apple Watch.
    /// </summary>
    /// <param name="inspectorUrl">The address.</param>
    /// <param name="cancellationToken">Stops the start.</param>
    /// <returns>A task that ends once the app was started.</returns>
    protected internal abstract Task StartAsync(Uri inspectorUrl, CancellationToken cancellationToken);

    /// <summary>Ends the app.</summary>
    /// <returns>A task that ends once it has ended.</returns>
    protected internal abstract Task StopAsync();

    /// <summary>Takes a picture of the screen, for RemoteWatch.TakeScreenshotAsync.</summary>
    /// <param name="cancellationToken">Stops it.</param>
    /// <returns>A PNG file of what the screen shows.</returns>
    protected internal virtual Task<byte[]> TakeScreenshotAsync(CancellationToken cancellationToken)
    {
        throw new NotSupportedException($"{GetType().Name} doesn't take screenshots: override its {nameof(TakeScreenshotAsync)}.");
    }
}
