using Watchious.Essentials;

namespace Watchious.Glance;

/// <summary>The app's own watch face, the project's WatchiousWatchFace, on Wear OS 6 and later.</summary>
/// <remarks>
/// The watch installs the face with the app, and the user finds it among the watch's other faces. The app can put it on the watch too:
/// <code>
/// if (state == WatchFaceState.Installed)
/// {
///     isOnWatch = await watchFace.ActivateAsync();
/// }
/// </code>
/// </remarks>
public interface IWatchFace
{
    /// <summary>Asks the watch for the face.</summary>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>NotSupported on an Apple Watch and before Wear OS 6.</returns>
    Task<WatchFaceState> GetStateAsync(CancellationToken cancellationToken = default);

    /// <summary>Makes the face the one on the watch, and installs it first when it isn't there.</summary>
    /// <remarks>
    /// The watch asks the user once whether the app may do so, and allows it once. When the user changes the face later, only the user can
    /// bring it back: with a long press on the watch face.
    /// </remarks>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>Whether the user has the face on the watch now. False after a no, and when the app has done it before.</returns>
    /// <exception cref="FeatureNotSupportedException">The watch takes no faces from apps.</exception>
    Task<bool> ActivateAsync(CancellationToken cancellationToken = default);
}
