namespace Watchious.Maps;

// What the maps of all platforms share: what the app may ask for.
internal abstract class MapService : IMap
{
    public Task<bool> TryOpenAsync(double latitude, double longitude, MapLaunchOptions? options = null)
    {
        Coordinates.ThrowIfNone(latitude, longitude);
        return OpenPointAsync(latitude, longitude, options ?? new MapLaunchOptions());
    }

    public Task<bool> TryOpenAsync(Placemark placemark, MapLaunchOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(placemark);
        options ??= new MapLaunchOptions();
        options = options with { Name = options.Name ?? placemark.FeatureName };
        if (placemark.Location is not null)
        {
            return TryOpenAsync(placemark.Location.Latitude, placemark.Location.Longitude, options);
        }

        var search = placemark.ToSearch();
        return search.Length > 0
            ? OpenSearchAsync(search, options)
            : throw new ArgumentException("The placemark has no Location, no address and no FeatureName.", nameof(placemark));
    }

    protected abstract Task<bool> OpenPointAsync(double latitude, double longitude, MapLaunchOptions options);

    protected abstract Task<bool> OpenSearchAsync(string search, MapLaunchOptions options);
}
