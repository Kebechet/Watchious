# Kebechet.Watchious.Messaging

Phone messaging for [Watchious](https://github.com/Kebechet/Watchious), a .NET MAUI alternative for Wear OS and watchOS,
using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as native SwiftUI
on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

Messages, messages with an answer, the application context, queued user infos and files between a watch app and its phone
app, with dictionaries of strings or objects as JSON. A handler gets what the phone sends also while the watch app is closed. It is wire-compatible with
[Plugin.Maui.WearableMessaging](https://github.com/Clinical-Support-Systems/Plugin.Maui.WearableMessaging), which the
phone app uses unchanged. On Wear OS it uses the Wearable Data Layer (Play Services), and the phone and watch apps must
share the applicationId and signing key. On watchOS it uses WatchConnectivity, and the watch app must be the iPhone
app's companion, installed from inside it.

## When an app needs it

When the watch app talks to a phone app. The SDK doesn't add it: the app references it at the SDK's version,
`$(WatchiousVersion)`, and registers it:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.Messaging" Version="$(WatchiousVersion)" />
</ItemGroup>
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off and give
`Kebechet.Watchious.Messaging` a `PackageVersion` there at the SDK's version, written out (a library project has no
`$(WatchiousVersion)`). Nothing reports it left at an older version, so an update of the SDK changes it too.

```csharp
using Watchious.Messaging;

builder.Services.AddPhoneMessaging();
builder.Services.AddPhoneMessageHandler<PlanUpdates>(); // an IPhoneMessageHandler, for what comes while the app is closed
builder.Services.AddPhoneFileHandler<PlanFiles>(); // an IPhoneFileHandler, the same for files
```

Then a page or service injects `IPhoneMessaging`. On watchOS, the SDK compiles the package's Swift
(`WatchConnectivity.swift`) into the app's SwiftUI host.

## In the preview

`dotnet run -f net10.0` and live mode have a [simulated phone](https://github.com/Kebechet/Watchious#a-phone-with-its-app), so messages can
be tried there with a debugger: it lists what the watch app sends, sends what you write, and answers from the project's
`Simulation/phone.json`.

## More

"Phone messaging, health and push notifications" and "Phone messages" in the
[Watchious README](https://github.com/Kebechet/Watchious#phone-messaging-health-and-push-notifications).
