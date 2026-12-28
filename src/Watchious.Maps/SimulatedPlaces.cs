using System.Globalization;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Maps;

// The preview's and live mode's: opens nothing on the computer, and the log has the place.
internal sealed class SimulatedMap(ILogger<SimulatedMap> logger) : MapService
{
    protected override Task<bool> OpenPointAsync(double latitude, double longitude, MapLaunchOptions options)
    {
        var point = string.Create(CultureInfo.InvariantCulture, $"{latitude:0.#####}, {longitude:0.#####}");
        return OpenAsync(string.IsNullOrWhiteSpace(options.Name) ? point : $"{options.Name} ({point})", options);
    }

    protected override Task<bool> OpenSearchAsync(string search, MapLaunchOptions options)
    {
        return OpenAsync(search, options);
    }

    private Task<bool> OpenAsync(string place, MapLaunchOptions options)
    {
        if (options.NavigationMode == NavigationMode.None)
        {
            logger.LogInformation("Opens the watch's map at {Place}", place);
        }
        else
        {
            logger.LogInformation("Opens the watch's map with the way to {Place}, {Mode}", place, options.NavigationMode);
        }

        return Task.FromResult(true);
    }
}

// The preview's and live mode's: made-up places, as neither Apple nor Google can be asked from a computer without an account. The same
// question always has the same answer.
internal sealed class SimulatedGeocoding(ISimulatedWatch watch, IConnectivity connectivity) : GeocodingService
{
    // The start of the preview's own way, for a watch that finds no position.
    private const double DefaultLatitude = 52.4735;
    private const double DefaultLongitude = 13.4020;
    // In degrees, about two kilometres to the north or south.
    private const double Surroundings = 0.02;

    // Where the user was at the first search, since places don't walk along.
    private Location? _center;

    public override bool IsSupported => true;

    protected override async Task<IReadOnlyList<Placemark>> FindAsync(double latitude, double longitude)
    {
        await AnswerAsync();
        return [CreatePlace(latitude, longitude)];
    }

    protected override async Task<IReadOnlyList<Placemark>> FindAsync(string address)
    {
        await AnswerAsync();
        _center ??= watch.ReadUser().Location;
        var hash = Hash(address.ToUpperInvariant());
        var latitude = (_center?.Latitude ?? DefaultLatitude) + Spread(hash) * Surroundings;
        var longitude = (_center?.Longitude ?? DefaultLongitude) + Spread(hash >> 16) * Surroundings;
        return [CreatePlace(Math.Clamp(latitude, -90, 90), Math.Clamp(longitude, -180, 180))];
    }

    // Asynchronous, as on a watch.
    private async Task AnswerAsync()
    {
        await Task.Yield();
        if (connectivity.NetworkAccess == NetworkAccess.None)
        {
            throw new IOException("The watch has no connection to look up places.");
        }
    }

    private Placemark CreatePlace(double latitude, double longitude)
    {
        // A number for about each 11 metres.
        var number = Hash(string.Create(CultureInfo.InvariantCulture, $"{latitude:0.0000},{longitude:0.0000}")) % 99 + 1;
        var text = number.ToString(CultureInfo.InvariantCulture);
        return new Placemark
        {
            Location = new Location(latitude, longitude, watch.Clock.GetUtcNow()),
            FeatureName = $"Sample Street {text}",
            Thoroughfare = "Sample Street",
            SubThoroughfare = text,
            PostalCode = "12345",
            Locality = "Sampletown",
            AdminArea = "Sample State",
            CountryName = "Sampleland",
            CountryCode = "ZZ",
        };
    }

    // From -1 to 1.
    private static double Spread(uint hash)
    {
        return (hash & 0xFFFF) / 32767.5 - 1;
    }

    // FNV-1a. A string's own hash code differs from one start of the app to the next.
    private static uint Hash(string text)
    {
        var hash = 2166136261;
        foreach (var letter in text)
        {
            hash = unchecked((hash ^ letter) * 16777619);
        }

        return hash;
    }
}
