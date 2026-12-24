# Kebechet.Watchious.Push

Push notifications for [Watchious](https://github.com/Kebechet/Watchious), a .NET MAUI alternative for Wear OS and
watchOS, using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as native
SwiftUI on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

What the app's server sends to the watch, through Apple's push service (APNs) on watchOS and Firebase Cloud Messaging on Wear
OS: alerts, and pushes with only data that run the app's C# while the app is closed.

## When an app needs it

When a server has something to tell the watch app. For notifications the app shows by itself, `ILocalNotifications` is enough.
The SDK doesn't add this package: the app references it at the SDK's version, `$(WatchiousVersion)`, and registers it:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.Push" Version="$(WatchiousVersion)" />
</ItemGroup>
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off and give
`Kebechet.Watchious.Push` a `PackageVersion` there at the SDK's version, written out (a library project has no
`$(WatchiousVersion)`). Nothing reports it left at an older version, so an update of the SDK changes it too.

```csharp
using Watchious.Push;

builder.Services.AddPushNotifications();
```

Then a page or service injects `IPushNotifications`, calls `RegisterAsync()` at each start of the app and sends the token to
the server. A class that implements `IPushHandler`, added with `builder.Services.AddPushHandler<T>()`, gets the pushes.

- **Wear OS:** put the `google-services.json` of the app's Firebase project into `Platforms/WearOS`. The server sends to the
  Firebase installation ID (`fid`), which is the token. A push has the app's
  [notification icon](https://github.com/Kebechet/Watchious/blob/main/src/Watchious.Sdk/README.md#app-icon), unless the manifest
  names another one for Firebase (`com.google.firebase.messaging.default_notification_icon`).
- **watchOS:** turn on Push Notifications for the App ID, and add `<WatchiousEntitlement Include="PushNotifications" />` to
  the project. The package adds the background mode `remote-notification`, for pushes with only data.

## More

"Push notifications" in the [Watchious README](https://github.com/Kebechet/Watchious#push-notifications).
