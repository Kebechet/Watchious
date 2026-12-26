# Kebechet.Watchious.Templates

The `dotnet new` template of [Watchious](https://github.com/Kebechet/Watchious), a .NET MAUI alternative for Wear OS
and watchOS, using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as
native SwiftUI on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## Install

```bash
dotnet new install Kebechet.Watchious.Templates
dotnet new watchious -n MyWatchApp
```

`--applicationId` sets the app's package name on Wear OS; by default it is made from the name, here
`com.companyname.mywatchapp`. On watchOS the watch app's bundle identifier is the applicationId plus `.watchkitapp`
(`com.companyname.mywatchapp.watchkitapp`; `WatchiousBundleIdentifier` sets another one), and its provisioning profiles
are for that identifier. The applicationId itself is the bundle identifier of the App Store package's watch-only
container.

`--platforms` says which watches the app is for. The preview on the computer (`dotnet run -f net10.0`) is always there.

| Option | The app is for | Workload it needs |
|---|---|---|
| none | both watches | `android`, and `ios` on the Mac |
| `--platforms wearos` | Wear OS | `android` |
| `--platforms watchos` | Apple Watch | none for the preview, `ios` on the Mac |

`--framework net11.0` makes an app on .NET 11: its target frameworks are `net11.0-android`, `net11.0-watchos` and
`net11.0`, and the commands say so too. The default is `net10.0`.
[What differs on .NET 11](https://github.com/Kebechet/Watchious#net-11).

`--tests` makes a second project with [tests of the app's screens](https://github.com/Kebechet/Watchious#testing-an-app), in xUnit and with
`Kebechet.Watchious.Testing`. The app and its tests then have a folder each, `MyWatchApp/MyWatchApp` and `MyWatchApp/MyWatchApp.Tests`, beside
`MyWatchApp.slnx`:

```bash
dotnet new watchious -n MyWatchApp --tests
cd MyWatchApp
dotnet test MyWatchApp.Tests
```

The project names `Kebechet.Watchious.Sdk` of this template's version,
`<Project Sdk="Kebechet.Watchious.Sdk/<version>">`: all Watchious packages share one version, and the SDK adds the
others at its own. `--sdk-version` names another version:

```bash
dotnet new watchious -n MyWatchApp --sdk-version <version>
```

The app is one project for both watches, built with `Kebechet.Watchious.Sdk`: a counter page (`MainPage.razor`),
`WatchiousProgram.cs`, which creates the app like MAUI's `MauiProgram.cs`, and `Platforms/WearOS`. The project has the
permissions for location, motion, health and push notifications commented out. Its target frameworks are `net10.0-android`
(Wear OS), `net10.0` (the desktop preview) and, on a Mac or with `WatchiousRemoteMac=user@host`, `net10.0-watchos`.
`dotnet run -f net10.0` runs the pages on the computer, and `dotnet run -f net10.0-android` or `-f net10.0-watchos` runs the
app on a watch, a simulator or an emulator and shows its log.

## More

What a first run needs, and the commands: "Try it" in the [Watchious README](https://github.com/Kebechet/Watchious#try-it).
Step by step, up to the app on your own watch:
[Apple Watch](https://github.com/Kebechet/Watchious/blob/main/docs/setup-watchos.md),
[Wear OS](https://github.com/Kebechet/Watchious/blob/main/docs/setup-wearos.md).
What doesn't work yet: [Known limitations](https://github.com/Kebechet/Watchious#known-limitations). Which versions of .NET, Xcode and the
watches it needs: [Supported versions](https://github.com/Kebechet/Watchious#supported-versions).
Building and running on a watch, a simulator or an emulator: its
[Project and packaging](https://github.com/Kebechet/Watchious#project-and-packaging).
Where an app's logs are, and what to do about an error of the build:
[Troubleshooting](https://github.com/Kebechet/Watchious/blob/main/docs/troubleshooting.md).
