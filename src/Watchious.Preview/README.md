# Kebechet.Watchious.Preview

The desktop preview and inspector of [Watchious](https://github.com/Kebechet/Watchious), a .NET MAUI alternative for Wear OS and watchOS,
using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as native SwiftUI
on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

NativeAOT has no C# debugger on Apple Watch, so this package runs a watch app on the computer instead:

- **Preview:** `dotnet run -f net10.0` runs the app's C# on the computer, where a .NET debugger works, and opens
  `http://localhost:5290`, a page that renders it in a Wear OS or Apple Watch frame. The page applies the same patches as
  the watch hosts and sends taps back as events, so breakpoints in the pages and services work. Lists at its top pick the
  watch, from the smallest to the largest, and the text size of its settings, controls beside it set the battery, the network, the
  always-on screen, the user's answers to permission questions, how fast the user moves along a route and the heart rate, a phone answers
  the app's messages, the app's notifications show over it, and its complications, Tiles and Smart Stack cards stand beside it. "All
  watches" shows a page on several watches side by side, with normal and with the largest text. It all works without an internet connection.
- **Hot Reload:** `dotnet watch -f net10.0` shows a change of a page as soon as it is saved, and with `-- --live` on the watch of live mode.
- **Live mode:** `dotnet run -f net10.0 -- --live` draws the app on a real watch, an emulator or a simulator, while its C# runs on
  the computer. The watch plays the haptics, shows the notifications and tells its sensors, position, battery and other
  [values of its own](https://github.com/Kebechet/Watchious#the-watch-in-live-mode). The page whose address it prints has the same
  controls as the preview for the rest.
- **Inspector:** `dotnet run -f net10.0 -- --inspector` opens `http://localhost:5292`, a page that mirrors the app
  running on a watch, simulator or emulator, with its live UI tree and a log of patches, events and errors.

`-- --no-browser` starts either without opening a browser, and `-- --urls=<url>` changes its address.
`-- --session-seconds=<seconds>` shortens the app's `IRuntimeSession`, to try its `Expiring` and `Ended`.

## When an app needs it

For the `net10.0` target framework, the preview, but an app doesn't reference it: `Kebechet.Watchious.Sdk` adds it to
that target framework at the SDK's version, with the program that starts it. Start from the template, which has the
`net10.0` target framework:

```bash
dotnet new install Kebechet.Watchious.Templates
dotnet new watchious -n MyWatchApp
```

## License

Watchious is MIT-licensed. This package also contains, unchanged, Google's Material Icons Round font (Apache-2.0):
`THIRD-PARTY-NOTICES.txt` in the package names it, with its license.

## More

How an app on a watch connects to the inspector, and live mode: "Preview, inspector and live mode" in the
[Watchious README](https://github.com/Kebechet/Watchious#preview-inspector-and-live-mode).
