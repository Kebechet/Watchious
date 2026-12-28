# Kebechet.Watchious.ActivityRecognition

Tells a [Watchious](https://github.com/Kebechet/Watchious) app what its user is doing. Watchious is a .NET MAUI alternative for
Wear OS and watchOS, using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as
native SwiftUI on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

Whether the user stands still, walks, runs, cycles or is in a vehicle, as the watch tells it from its sensors: Core Motion on
watchOS and Google Play services' Activity Recognition on Wear OS.

## When an app needs it

For example to offer a workout when the user starts to run, or to remember where the car was parked. A workout that the user
starts is measured by `Kebechet.Watchious.Health`, and `IPedometer`, which every app has, counts steps. The SDK doesn't add this
package: the app references it at the SDK's version, `$(WatchiousVersion)`, says why it needs the permission, and registers it:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.ActivityRecognition" Version="$(WatchiousVersion)" />
  <WatchiousUsageDescription Include="Motion" Text="Shows whether you walk or run." />
</ItemGroup>
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off and give
`Kebechet.Watchious.ActivityRecognition` a `PackageVersion` there at the SDK's version, written out (a library project has no
`$(WatchiousVersion)`). Nothing reports it left at an older version, so an update of the SDK changes it too.

```csharp
using Watchious.ActivityRecognition;

builder.Services.AddActivityRecognition();
```

Then a page or service injects `IActivityRecognition`, subscribes to `ActivityChanged` and calls `StartAsync()`, which asks the
user for the permission.

## More

"What the user is doing" in the [Watchious README](https://github.com/Kebechet/Watchious#what-the-user-is-doing).
