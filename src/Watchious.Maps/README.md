# Kebechet.Watchious.Maps

Places for a [Watchious](https://github.com/Kebechet/Watchious) app. Watchious is a .NET MAUI alternative for Wear OS and
watchOS, using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as native SwiftUI
on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

- `IGeocoding`: the address of a position, and the position of an address. MapKit on watchOS and Android's `Geocoder` on Wear OS.
- `IMap`: opens a place, or the way there, in the watch's own map app: Apple Maps on watchOS, and on Wear OS the map app that the
  user has.

Both have .NET MAUI's names.

## When an app needs it

To say where something is in words, or to lead the user there. The position itself comes from `IGeolocation`, and the distance
between two positions from `Location.CalculateDistance`: every app has both. The SDK doesn't add this package: the app references
it at the SDK's version, `$(WatchiousVersion)`, and registers it:

```xml
<PackageReference Include="Kebechet.Watchious.Maps" Version="$(WatchiousVersion)" />
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off and give `Kebechet.Watchious.Maps` a
`PackageVersion` there at the SDK's version, written out (a library project has no `$(WatchiousVersion)`). Nothing reports it
left at an older version, so an update of the SDK changes it too.

```csharp
using Watchious.Maps;

builder.Services.AddMaps();
```

Then a page or service injects `IGeocoding` or `IMap`:

```csharp
var places = await Geocoding.GetPlacemarksAsync(location);
text = places.Count > 0 ? $"{places[0].Thoroughfare} {places[0].SubThoroughfare}, {places[0].Locality}" : "No address";
```

## More

"Places" in the [Watchious README](https://github.com/Kebechet/Watchious#places).
