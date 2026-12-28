using Watchious.Essentials;

namespace Watchious.Maps;

// What the searches of all platforms share: what the app may ask for.
internal abstract class GeocodingService : IGeocoding
{
    // As many as MAUI asks Android for.
    protected const int MaximumPlaces = 10;

    public abstract bool IsSupported { get; }

    public Task<IReadOnlyList<Placemark>> GetPlacemarksAsync(double latitude, double longitude, CancellationToken cancellationToken = default)
    {
        Coordinates.ThrowIfNone(latitude, longitude);
        ThrowIfNotSupported();
        return FindAsync(latitude, longitude).WaitAsync(cancellationToken);
    }

    public Task<IReadOnlyList<Location>> GetLocationsAsync(string address, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(address);
        ThrowIfNotSupported();
        return LocateAsync(address.Trim()).WaitAsync(cancellationToken);
    }

    protected abstract Task<IReadOnlyList<Placemark>> FindAsync(double latitude, double longitude);

    protected abstract Task<IReadOnlyList<Placemark>> FindAsync(string address);

    private async Task<IReadOnlyList<Location>> LocateAsync(string address)
    {
        var places = await FindAsync(address);
        return places.Select(place => place.Location).OfType<Location>().ToList();
    }

    private void ThrowIfNotSupported()
    {
        if (!IsSupported)
        {
            throw new FeatureNotSupportedException("The watch can't look up places.");
        }
    }
}
