using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Maps;

// Apple Maps through the SwiftUI host (watchOS/Maps.swift).
internal sealed class AppleMap(IGeocoding geocoding, ILogger<AppleMap> logger) : MapService
{
    protected override async Task<bool> OpenPointAsync(double latitude, double longitude, MapLaunchOptions options)
    {
        var answer = await AppleMapsAnswers.AskAsync(token => AppleMapsAnswers.Open(latitude, longitude, options.Name, (int)options.NavigationMode, token));
        return answer.Length > 0;
    }

    // MapKit opens points only.
    protected override async Task<bool> OpenSearchAsync(string search, MapLaunchOptions options)
    {
        try
        {
            var locations = await geocoding.GetLocationsAsync(search);
            return locations.Count > 0 && await OpenPointAsync(locations[0].Latitude, locations[0].Longitude, options);
        }
        catch (IOException exception)
        {
            logger.LogWarning("Apple Maps isn't opened, as {Place} wasn't found: {Reason}", search, exception.Message);
            return false;
        }
    }
}

internal sealed class AppleGeocoding : GeocodingService
{
    public override bool IsSupported => true;

    protected override async Task<IReadOnlyList<Placemark>> FindAsync(double latitude, double longitude)
    {
        var answer = await AppleMapsAnswers.AskAsync(token => AppleMapsAnswers.FindAddress(latitude, longitude, token));
        return ApplePlace.Read(answer, DateTimeOffset.UtcNow);
    }

    protected override async Task<IReadOnlyList<Placemark>> FindAsync(string address)
    {
        var answer = await AppleMapsAnswers.AskAsync(token => AppleMapsAnswers.FindLocation(address, token));
        return ApplePlace.Read(answer, DateTimeOffset.UtcNow);
    }
}

// A place of watchOS/Maps.swift.
internal sealed record ApplePlace(
    double Latitude,
    double Longitude,
    string? Name,
    string? CountryCode,
    string? Country,
    string? PostalCode,
    string? AdminArea,
    string? SubAdminArea,
    string? Locality,
    string? SubLocality,
    string? Thoroughfare,
    string? SubThoroughfare)
{
    public static IReadOnlyList<Placemark> Read(string json, DateTimeOffset time)
    {
        var places = JsonSerializer.Deserialize(json, ApplePlaceJsonContext.Default.ApplePlaceArray) ?? [];
        return places.Select(place => new Placemark
        {
            Location = new Location(place.Latitude, place.Longitude, time),
            CountryCode = place.CountryCode,
            CountryName = place.Country,
            FeatureName = place.Name,
            PostalCode = place.PostalCode,
            SubLocality = place.SubLocality,
            Thoroughfare = place.Thoroughfare,
            SubThoroughfare = place.SubThoroughfare,
            Locality = place.Locality,
            AdminArea = place.AdminArea,
            SubAdminArea = place.SubAdminArea,
        }).ToList();
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ApplePlace[]))]
internal sealed partial class ApplePlaceJsonContext : JsonSerializerContext;

// The calls of the SwiftUI host, which answers each with the token that it got.
internal static partial class AppleMapsAnswers
{
    private static readonly ConcurrentDictionary<long, TaskCompletionSource<string>> Pending = new();
    private static long _lastToken;

    static unsafe AppleMapsAnswers()
    {
        SetCallback(&OnAnswer);
    }

    // Throws IOException when MapKit has no answer.
    public static Task<string> AskAsync(Action<long> ask)
    {
        var token = Interlocked.Increment(ref _lastToken);
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        Pending[token] = completion;
        ask(token);
        return completion.Task;
    }

    // Exceptions must not escape into Swift.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnAnswer(long token, int isError, byte* text)
    {
        if (!Pending.TryRemove(token, out var completion))
        {
            return;
        }

        var answer = Marshal.PtrToStringUTF8((nint)text) ?? "";
        if (isError == 0)
        {
            completion.TrySetResult(answer);
        }
        else
        {
            completion.TrySetException(new IOException($"Apple Maps gave no answer: {answer}"));
        }
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_maps_open", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void Open(double latitude, double longitude, string? name, int navigationMode, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_maps_find_address")]
    public static partial void FindAddress(double latitude, double longitude, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_maps_find_location", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void FindLocation(string address, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_maps_set_callback")]
    private static unsafe partial void SetCallback(delegate* unmanaged[Cdecl]<long, int, byte*, void> onAnswer);
}
