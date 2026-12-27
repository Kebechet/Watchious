using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Watchious.Essentials;

namespace Watchious.Samples.Counter;

public enum Sky
{
    Clear,
    Cloudy,
    Fog,
    Rain,
    Snow,
    Thunderstorm,
}

public sealed record WeatherReport(double Temperature, Sky Sky, bool IsDay, DateTimeOffset Time);

// The recipe of docs/weather.md, with Open-Meteo (https://open-meteo.com), which needs no key.
public sealed class WeatherService(HttpClient http, IGeolocation geolocation, IPreferences preferences, TimeProvider clock)
{
    private const string LastKey = "sample_weather";

    private static readonly TimeSpan FreshTime = TimeSpan.FromMinutes(30);

    public WeatherReport? GetLast()
    {
        var json = preferences.Get(LastKey, null);
        return json is null ? null : JsonSerializer.Deserialize(json, WeatherJson.Default.WeatherReport);
    }

    // The last report while it is fresh, else a new one. Null when the watch doesn't find out where it is.
    public async Task<WeatherReport?> GetAsync(CancellationToken cancellationToken)
    {
        var last = GetLast();
        if (last is not null && (clock.GetUtcNow() - last.Time).Duration() < FreshTime)
        {
            return last;
        }

        var location = await FindLocationAsync(cancellationToken);
        if (location is null)
        {
            return null;
        }

        // Two decimals are about a kilometer: enough for the weather, and the service needn't know the user's street. The invariant culture
        // writes them with a point. A Slovak watch would write a comma, which Open-Meteo reads as two other places.
        var address = string.Create(
            CultureInfo.InvariantCulture,
            $"https://api.open-meteo.com/v1/forecast?latitude={location.Latitude:0.##}&longitude={location.Longitude:0.##}&current=temperature_2m,weather_code,is_day");
        var forecast = await http.GetFromJsonAsync(address, WeatherJson.Default.Forecast, cancellationToken)
            ?? throw new JsonException("The weather service answered with nothing.");
        var report = new WeatherReport(forecast.Current.Temperature, SkyOf(forecast.Current.WeatherCode), forecast.Current.IsDay == 1, clock.GetUtcNow());
        preferences.Set(LastKey, JsonSerializer.Serialize(report, WeatherJson.Default.WeatherReport));
        return report;
    }

    // The position of the last hour comes at once. Finding a new one takes the watch some seconds, also without the GPS.
    private async Task<Location?> FindLocationAsync(CancellationToken cancellationToken)
    {
        var last = await geolocation.GetLastKnownLocationAsync();
        if (last is not null && clock.GetUtcNow() - last.Timestamp < TimeSpan.FromHours(1))
        {
            return last;
        }

        var request = new GeolocationRequest { DesiredAccuracy = GeolocationAccuracy.Low, Timeout = TimeSpan.FromSeconds(20) };
        return await geolocation.GetLocationAsync(request, cancellationToken) ?? last;
    }

    // The WMO's codes, as https://open-meteo.com/en/docs lists them.
    private static Sky SkyOf(int weatherCode)
    {
        return weatherCode switch
        {
            <= 1 => Sky.Clear,
            <= 3 => Sky.Cloudy,
            <= 48 => Sky.Fog,
            <= 67 => Sky.Rain,
            <= 77 => Sky.Snow,
            <= 82 => Sky.Rain,
            <= 86 => Sky.Snow,
            _ => Sky.Thunderstorm,
        };
    }
}

internal sealed record Forecast(CurrentWeather Current);

internal sealed record CurrentWeather(
    [property: JsonPropertyName("temperature_2m")] double Temperature,
    [property: JsonPropertyName("weather_code")] int WeatherCode,
    [property: JsonPropertyName("is_day")] int IsDay);

// Generated code reads the JSON, as reflection can fail in an Apple Watch app, which is trimmed.
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(Forecast))]
[JsonSerializable(typeof(WeatherReport))]
internal sealed partial class WeatherJson : JsonSerializerContext;
