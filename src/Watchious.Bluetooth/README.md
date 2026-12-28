# Kebechet.Watchious.Bluetooth

Connects a [Watchious](https://github.com/Kebechet/Watchious) app to Bluetooth LE devices. Watchious is a .NET MAUI alternative for
Wear OS and watchOS, using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as
native SwiftUI on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

The watch finds a device nearby, such as a heart rate strap or a power meter, connects to it without the phone, and reads, writes and
listens to its values: Core Bluetooth on watchOS and Android's Bluetooth on Wear OS. `HeartRateStrap` reads the heart rate and the times
between the beats from any strap with Bluetooth's standard Heart Rate Service.

## When an app needs it

For a strap or a sensor of the user's. The watch's own heart rate comes from `Kebechet.Watchious.Health`. The SDK doesn't add this
package: the app references it at the SDK's version, `$(WatchiousVersion)`, says why it needs the permission, and registers it:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.Bluetooth" Version="$(WatchiousVersion)" />
  <WatchiousUsageDescription Include="Bluetooth" Text="Reads your heart rate strap." />
</ItemGroup>
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off and give
`Kebechet.Watchious.Bluetooth` a `PackageVersion` there at the SDK's version, written out (a library project has no
`$(WatchiousVersion)`). Nothing reports it left at an older version, so an update of the SDK changes it too.

```csharp
using Watchious.Bluetooth;

builder.Services.AddBluetooth();
```

Then a page or service injects `IBluetooth`, subscribes to `DeviceFound`, calls `StartScanAsync([HeartRateStrap.Service])`, which asks
the user for the permission, and connects with `ConnectAsync(found.Id)`.

## More

"Bluetooth devices" in the [Watchious README](https://github.com/Kebechet/Watchious#bluetooth-devices).
