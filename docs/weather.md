# The weather in a watch app

There is no weather service for both watches: an Apple Watch has WeatherKit, and Wear OS has nothing. Any weather service on the
web works on both, with `HttpClient`, the watch's position and a few lines of JSON. Device > Weather in the Counter sample does
all of this:

```bash
dotnet run -f net10.0 --project samples/Watchious.Samples.Counter.App      # the preview: open Device > Weather
```

Copy [WeatherService.cs](../samples/Watchious.Samples.Counter/WeatherService.cs), which has the position, the request, the JSON
and the last report, and [WeatherPage.razor](../samples/Watchious.Samples.Counter/WeatherPage.razor), which shows it with a
message for each thing that can go wrong.

## What the recipe does

**One `HttpClient` for the whole app.** It uses the watch's own network stack, which on an Apple Watch is the only one that
works. The page would wait 100 seconds for a slow phone without the shorter timeout:

```csharp
builder.Services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(20) });
builder.Services.AddSingleton<WeatherService>();
```

⚠️ Don't give it a `SocketsHttpHandler`, which has no network on an Apple Watch
([`WATCHIOUS023`](troubleshooting.md#watchious023)). A client from `AddHttpClient` should work too, but wasn't tried on a real
Apple Watch yet. Use only `https` addresses, as Release builds on both watches refuse others.

**A rough position.** `GeolocationAccuracy.Low` leaves the GPS off and is enough for the weather. The last known position comes
at once, and does as long as it isn't older than an hour:

```csharp
var last = await geolocation.GetLastKnownLocationAsync();
if (last is not null && clock.GetUtcNow() - last.Timestamp < TimeSpan.FromHours(1))
{
    return last;
}

var request = new GeolocationRequest { DesiredAccuracy = GeolocationAccuracy.Low, Timeout = TimeSpan.FromSeconds(20) };
return await geolocation.GetLocationAsync(request, cancellationToken) ?? last;
```

The app declares in its project what it needs the position for ([Location](../README.md#location)). An app that doesn't want to
ask can let the user pick a city instead.

**An address in the invariant culture.** ⚠️ `$"latitude={location.Latitude}"` gives `latitude=49,17` on a Slovak or German
watch. Open-Meteo reads that as two other places, and answers without an error:

```csharp
var address = string.Create(CultureInfo.InvariantCulture, $"https://…/forecast?latitude={location.Latitude:0.##}&longitude={location.Longitude:0.##}");
```

Two decimals are about a kilometer. The service needn't know the street.

**JSON with generated code.** The build trims an Apple Watch app, so reading a type of your own by reflection can fail there and
work everywhere else:

```csharp
var forecast = await http.GetFromJsonAsync(address, WeatherJson.Default.Forecast, cancellationToken);

[JsonSerializable(typeof(Forecast))]
internal sealed partial class WeatherJson : JsonSerializerContext;
```

**The last report in `IPreferences`,** with its time. The page shows it at once, and asks for a new one only after 30 minutes:
when it opens, and when the user comes back to the app (`IAppLifecycle`). So a glance costs no request, and without a connection
the user still sees the last report and when it is from.

**A message for each problem:**

| What happened | What the page gets |
|---|---|
| The user didn't allow the location | `PermissionException` |
| The watch's location is turned off | `FeatureNotEnabledException` |
| The watch doesn't find out where it is | null |
| No connection, or the service has a problem | `HttpRequestException` or `IOException` |
| The connection through the phone is too slow | `OperationCanceledException`, after the `HttpClient`'s timeout |
| A hotel's Wi-Fi answers with its sign-in page | `JsonException` |

To have a new report before the user looks, ask for it in a background task (`IBackgroundTasks`).

## Which weather service

| Service | Key | Good to know |
|---|---|---|
| [Open-Meteo](https://open-meteo.com/en/docs), as in the sample | none | Free only for [non-commercial use](https://open-meteo.com/en/terms), which an app with ads or a subscription isn't. Show a link to it beside the weather. |
| [MET Norway](https://api.met.no/doc/TermsOfService) | none | Also for commercial apps. Each request must name your app and a contact in its `User-Agent`, and the app must name the source. They recommend a server of your own in between, which hides the users' addresses from them. |
| [WeatherKit REST API](https://developer.apple.com/documentation/weatherkitrestapi) | yes | 500,000 requests a month come with the Apple Developer Program. The app must show [Apple Weather's mark and its legal link](https://developer.apple.com/weatherkit/), also on Wear OS. |

🛑 **A key doesn't belong in the app.** Anyone can read it out of the app's package. For a service with a key, the app asks a
server of your own, and that server asks the service. This holds for WeatherKit too: its token is signed with your private key,
so [your server signs
it](https://developer.apple.com/documentation/weatherkitrestapi/request-authentication-for-weatherkit-rest-api).

The terms are of 27 December 2026. Read them again before you publish.
