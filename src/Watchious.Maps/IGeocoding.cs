using Watchious.Essentials;

namespace Watchious.Maps;

/// <summary>MAUI Essentials' IGeocoding: the address of a position, and the position of an address.</summary>
/// <remarks>
/// Apple Maps answers on an Apple Watch, and on Wear OS Google Play services, in the language of the watch. Both ask over the network and
/// need no permission of the user. Apple answers only so many questions of one app in a short time, so an app asks when the user wants to
/// know, and not for each position.
/// </remarks>
public interface IGeocoding
{
    /// <summary>Whether the watch can look up places at all. Some Wear OS watches can't.</summary>
    bool IsSupported { get; }

    /// <summary>What is at a point.</summary>
    /// <param name="latitude">The latitude in degrees.</param>
    /// <param name="longitude">The longitude in degrees.</param>
    /// <param name="cancellationToken">Stops waiting for the answer.</param>
    /// <returns>The places there, the best one first. None when nothing is known there, such as at sea.</returns>
    /// <exception cref="FeatureNotSupportedException">The watch can't look up places.</exception>
    /// <exception cref="IOException">No answer came, such as without a connection.</exception>
    Task<IReadOnlyList<Placemark>> GetPlacemarksAsync(double latitude, double longitude, CancellationToken cancellationToken = default);

    /// <summary>Where an address is.</summary>
    /// <param name="address">The address as one writes it, or the name of a well-known place.</param>
    /// <param name="cancellationToken">Stops waiting for the answer.</param>
    /// <returns>The positions that fit, the best one first. None when nothing fits.</returns>
    /// <exception cref="FeatureNotSupportedException">The watch can't look up places.</exception>
    /// <exception cref="IOException">No answer came, such as without a connection.</exception>
    Task<IReadOnlyList<Location>> GetLocationsAsync(string address, CancellationToken cancellationToken = default);
}

/// <summary>More ways to call IGeocoding.</summary>
public static class GeocodingExtensions
{
    /// <summary>What is at a position, such as one of IGeolocation.</summary>
    /// <param name="geocoding">The watch's search for places.</param>
    /// <param name="location">The position.</param>
    /// <param name="cancellationToken">Stops waiting for the answer.</param>
    /// <returns>The places there, the best one first. None when nothing is known there, such as at sea.</returns>
    /// <exception cref="FeatureNotSupportedException">The watch can't look up places.</exception>
    /// <exception cref="IOException">No answer came, such as without a connection.</exception>
    public static Task<IReadOnlyList<Placemark>> GetPlacemarksAsync(
        this IGeocoding geocoding, Location location, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(location);
        return geocoding.GetPlacemarksAsync(location.Latitude, location.Longitude, cancellationToken);
    }
}
