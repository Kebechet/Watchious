namespace Watchious.Maps;

// For a test without a watch.
internal sealed class UnavailableGeocoding : GeocodingService
{
    public override bool IsSupported => false;

    protected override Task<IReadOnlyList<Placemark>> FindAsync(double latitude, double longitude)
    {
        throw new NotSupportedException();
    }

    protected override Task<IReadOnlyList<Placemark>> FindAsync(string address)
    {
        throw new NotSupportedException();
    }
}
