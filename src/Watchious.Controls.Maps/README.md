# Kebechet.Watchious.Controls.Maps

A map for a [Watchious](https://github.com/Kebechet/Watchious) app. Watchious is a .NET MAUI alternative for Wear OS and
watchOS, using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as native SwiftUI
on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

- `Map`: Apple's map on watchOS and Google's on Wear OS. It shows where the user is and follows them, the finger moves it, and
  the crown zooms.
- `Pin`: marks a place on it.
- `Polyline`: a line on it, such as the way of a walk.

All three have .NET MAUI's names.

⚠️ **On Wear OS the streets need a Google Maps key of the app's own.** Without one the map is a sketch: the pins, the lines and the
user over an empty grid, which moves and zooms like the map. "Maps" in the README below says how to get a key.

## When an app needs it

To show places or a way in the app itself. To open the watch's own map app, or for the address of a position, use
`Kebechet.Watchious.Maps`. The SDK doesn't add this package: the app references it at the SDK's version, `$(WatchiousVersion)`.
It has nothing to register:

```xml
<PackageReference Include="Kebechet.Watchious.Controls.Maps" Version="$(WatchiousVersion)" />
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off and give
`Kebechet.Watchious.Controls.Maps` a `PackageVersion` there at the SDK's version, written out (a library project has no
`$(WatchiousVersion)`). Nothing reports it left at an older version, so an update of the SDK changes it too.

```razor
@using Watchious.Controls.Maps

<Map @bind-IsFollowingUser="isFollowing" Description="Your walk">
    <Polyline Geopath="walk" />
    <Pin Location="car" Label="Car" />
</Map>
```

## More

"Maps" in the [Watchious README](https://github.com/Kebechet/Watchious#maps).
