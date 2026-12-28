using Watchious.Essentials;

namespace Watchious.Maps;

/// <summary>MAUI Essentials' IMap: shows a place in the watch's own map app, or the way there.</summary>
/// <remarks>
/// Apple Maps on an Apple Watch. On Wear OS the map app that the user installed, such as Google Maps; a watch without one opens nothing.
/// </remarks>
public interface IMap
{
    /// <summary>Opens the map app at a point.</summary>
    /// <param name="latitude">The latitude in degrees.</param>
    /// <param name="longitude">The longitude in degrees.</param>
    /// <param name="options">The name of the place there, and whether to show the way. Null for the place alone.</param>
    /// <returns>False when the watch has no app for it.</returns>
    Task<bool> TryOpenAsync(double latitude, double longitude, MapLaunchOptions? options = null);

    /// <summary>Opens the map app at a place: at its Location, or else at what the watch finds for its address.</summary>
    /// <param name="placemark">The place, with a Location, an address or a FeatureName.</param>
    /// <param name="options">The name of the place, and whether to show the way. Null for the place alone.</param>
    /// <returns>False when the watch has no app for it, or an Apple Watch doesn't find the address.</returns>
    Task<bool> TryOpenAsync(Placemark placemark, MapLaunchOptions? options = null);
}

/// <summary>What the map app shows.</summary>
public sealed record MapLaunchOptions
{
    /// <summary>The name of the place. Null for a placemark's own FeatureName, or no name.</summary>
    public string? Name { get; init; }

    /// <summary>Whether to show the way from the user's position, and for which vehicle. None shows the place.</summary>
    public NavigationMode NavigationMode { get; init; }
}

/// <summary>How the user gets there.</summary>
public enum NavigationMode
{
    /// <summary>No way, only the place.</summary>
    None,

    /// <summary>What the user chose in the map app.</summary>
    Default,

    /// <summary>By bike.</summary>
    Bicycling,

    /// <summary>By car.</summary>
    Driving,

    /// <summary>By bus and train. The same as Default on Wear OS, whose link has no word for it.</summary>
    Transit,

    /// <summary>On foot.</summary>
    Walking,
}

/// <summary>More ways to call IMap.</summary>
public static class MapExtensions
{
    /// <summary>Opens the map app at a position, such as one of IGeolocation.</summary>
    /// <param name="map">The map app.</param>
    /// <param name="location">The position.</param>
    /// <param name="options">The name of the place there, and whether to show the way. Null for the place alone.</param>
    /// <returns>False when the watch has no app for it.</returns>
    public static Task<bool> TryOpenAsync(this IMap map, Location location, MapLaunchOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(location);
        return map.TryOpenAsync(location.Latitude, location.Longitude, options);
    }

    /// <summary>Opens the map app at a position, for an app that can't do without.</summary>
    /// <param name="map">The map app.</param>
    /// <param name="location">The position.</param>
    /// <param name="options">The name of the place there, and whether to show the way. Null for the place alone.</param>
    /// <returns>A task that ends when the map app is opened.</returns>
    /// <exception cref="FeatureNotSupportedException">The watch has no app for it.</exception>
    public static Task OpenAsync(this IMap map, Location location, MapLaunchOptions? options = null)
    {
        return ThrowIfNotOpenedAsync(map.TryOpenAsync(location, options));
    }

    /// <summary>Opens the map app at a point, for an app that can't do without.</summary>
    /// <param name="map">The map app.</param>
    /// <param name="latitude">The latitude in degrees.</param>
    /// <param name="longitude">The longitude in degrees.</param>
    /// <param name="options">The name of the place there, and whether to show the way. Null for the place alone.</param>
    /// <returns>A task that ends when the map app is opened.</returns>
    /// <exception cref="FeatureNotSupportedException">The watch has no app for it.</exception>
    public static Task OpenAsync(this IMap map, double latitude, double longitude, MapLaunchOptions? options = null)
    {
        return ThrowIfNotOpenedAsync(map.TryOpenAsync(latitude, longitude, options));
    }

    /// <summary>Opens the map app at a place, for an app that can't do without.</summary>
    /// <param name="map">The map app.</param>
    /// <param name="placemark">The place, with a Location, an address or a FeatureName.</param>
    /// <param name="options">The name of the place, and whether to show the way. Null for the place alone.</param>
    /// <returns>A task that ends when the map app is opened.</returns>
    /// <exception cref="FeatureNotSupportedException">The watch has no app for it, or an Apple Watch doesn't find the address.</exception>
    public static Task OpenAsync(this IMap map, Placemark placemark, MapLaunchOptions? options = null)
    {
        return ThrowIfNotOpenedAsync(map.TryOpenAsync(placemark, options));
    }

    private static async Task ThrowIfNotOpenedAsync(Task<bool> opening)
    {
        var isOpened = await opening;
        if (!isOpened)
        {
            throw new FeatureNotSupportedException("The watch has no map app for this place.");
        }
    }
}
