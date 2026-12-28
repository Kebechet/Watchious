using Android.Content;
using Android.Locations;
using Location = Watchious.Essentials.Location;

namespace Watchious.Maps.WearOS;

// Android's Geocoder, which Google Play services answers on a watch.
internal sealed class WearOSGeocoding(Context context) : GeocodingService
{
    public override bool IsSupported => Geocoder.IsPresent;

    protected override async Task<IReadOnlyList<Placemark>> FindAsync(double latitude, double longitude)
    {
        using var geocoder = new Geocoder(context);
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            using var answer = new Answer();
            geocoder.GetFromLocation(latitude, longitude, MaximumPlaces, answer);
            return await answer.Places;
        }

        await LeaveThreadAsync().ConfigureAwait(false);
        try
        {
            return ToPlacemarks(geocoder.GetFromLocation(latitude, longitude, MaximumPlaces));
        }
        catch (Java.IO.IOException exception)
        {
            throw NoAnswer(exception.Message);
        }
    }

    protected override async Task<IReadOnlyList<Placemark>> FindAsync(string address)
    {
        using var geocoder = new Geocoder(context);
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            using var answer = new Answer();
            geocoder.GetFromLocationName(address, MaximumPlaces, answer);
            return await answer.Places;
        }

        await LeaveThreadAsync().ConfigureAwait(false);
        try
        {
            return ToPlacemarks(geocoder.GetFromLocationName(address, MaximumPlaces));
        }
        catch (Java.IO.IOException exception)
        {
            throw NoAnswer(exception.Message);
        }
    }

    // Before Android 13 the geocoder keeps the thread until the answer is there.
    private static async Task LeaveThreadAsync()
    {
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
    }

    private static IOException NoAnswer(string? reason)
    {
        return new IOException($"The watch couldn't look up places: {reason}");
    }

    private static List<Placemark> ToPlacemarks(IList<Address>? addresses)
    {
        return addresses?.Select(ToPlacemark).ToList() ?? [];
    }

    private static Placemark ToPlacemark(Address address)
    {
        return new Placemark
        {
            Location = address.HasLatitude && address.HasLongitude ? new Location(address.Latitude, address.Longitude, DateTimeOffset.UtcNow) : null,
            CountryCode = address.CountryCode,
            CountryName = address.CountryName,
            FeatureName = address.FeatureName,
            PostalCode = address.PostalCode,
            SubLocality = address.SubLocality,
            Thoroughfare = address.Thoroughfare,
            SubThoroughfare = address.SubThoroughfare,
            Locality = address.Locality,
            AdminArea = address.AdminArea,
            SubAdminArea = address.SubAdminArea,
        };
    }

    private sealed class Answer : Java.Lang.Object, Geocoder.IGeocodeListener
    {
        private readonly TaskCompletionSource<IReadOnlyList<Placemark>> _places = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<IReadOnlyList<Placemark>> Places => _places.Task;

        public void OnGeocode(IList<Address> addresses)
        {
            _places.TrySetResult(ToPlacemarks(addresses));
        }

        public void OnError(string? errorMessage)
        {
            _places.TrySetException(NoAnswer(errorMessage));
        }
    }
}
