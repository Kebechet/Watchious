# Demo apps

Two watch apps made the way a user makes one: `dotnet new watchious`, built from the `Kebechet.Watchious.*` packages on
nuget.org, with nothing from this repository's sources. Copy one out of the repository and it builds as it is.

| App | What it is | What it shows |
|---|---|---|
| [DotNetSplash](DotNetSplash) | MAUI's splash screen: the .NET bot and wordmark on `#512BD4` | the app's background from `ConfigureTheme`; a page that doesn't scroll, centered; SVG images from `Resources/Images`; the bot on purple as its icon on both watches, from one `WatchiousAppIcon` item |
| [Breathing](Breathing) | Guided breathing: pick a pattern (Box, 4-7-8, Calm) and a number of breaths, then breathe with the watch, which taps your wrist at each step and shows your heart rate, while a glow grows as you breathe in and shrinks as you breathe out | a `List`; navigation with route parameters (`Routes.Session(...)`); `Picker` and `Toggle`; `IPreferences` (the choices and the totals stay on the watch); `IHaptics`; the live heart rate with `Kebechet.Watchious.Health`, after asking the user once, and on an Apple Watch in a workout that Health doesn't keep; `IDeviceDisplay.KeepScreenOn` (on watchOS a mindfulness session, for a user who refuses workouts); `IAppLifecycle` (a session waits while the app is away); a theme gradient, and a page's own `RadialGradientBrush` with a `BackgroundAnimation`, which the watch draws from one change for each step; seconds that roll (`ContentTransition.NumericText`); its icon, the template's ring tinted with `ForegroundTintColor`; tests of its pages with `Kebechet.Watchious.Testing` |

[`samples/`](../samples) is the other kind of app: it builds from the repository's sources, to work on Watchious
itself, and shows every control and watch API.

## Run

```bash
cd demo/Breathing
dotnet run -f net10.0                     # the preview, in a browser
dotnet build -t:Run -f net10.0-android    # Wear OS: the emulator or a watch
dotnet build -t:Run -f net10.0-watchos    # watchOS: the simulator, on a Mac
```

On Windows, a Mac builds the watchOS app: `-p:WatchiousRemoteMac=user@host` (README, "Project and packaging").

`Breathing.Tests` runs Breathing's pages on .NET, without a watch, with `TestWatch` of
[`Kebechet.Watchious.Testing`](../README.md#testing-an-app):
`dotnet test --project demo/Breathing.Tests/Breathing.Tests.csproj`.

`dotnet build -t:WatchiousScreenshots -tl:off -f net10.0-android` takes pictures of a demo's pages for the stores, on the emulator or a
watch ([Pictures for the stores](../src/Watchious.Sdk/README.md#pictures-for-the-stores)).

The workflows that ship a watch app to Google Play and TestFlight ([From CI](../docs/shipping.md#from-ci)) are set to Breathing, and
`release-recipes.yml` tries them with it.

## What each demo changed

The first commit of `demo/` is the template's output as it is (of 0.2.0-preview.1); the commits after it are what each
demo adds, and the moves to newer versions: 0.3.0-preview.1, whose template draws the icon from a `WatchiousAppIcon`,
0.3.1-preview.1, and 0.4.0-preview.1, with its heart rate, animations, SVG images and `Kebechet.Watchious.Testing`.

`demo/Directory.Build.props` and `Directory.Build.targets` are empty so that the repository's own build settings, which
build apps from its sources, don't reach the demos. A copy outside the repository doesn't need them.

⚠️ **Each project names the SDK's version**, `<Project Sdk="Kebechet.Watchious.Sdk/0.4.0-preview.1">`, and `Breathing.Tests` the same one for
`Kebechet.Watchious.Testing`. After a release, a follow-up commit moves both demos to the new version; `publish.yml` can't, because it runs before the packages exist.

## Images

`DotNetSplash` has the .NET bot and the .NET wordmark from .NET MAUI's own templates (`dotnet_bot.svg` of
`maui-blazor` and `splash.svg` of `maui-mobile`, https://github.com/dotnet/maui): the bot for the icon and the page, and the
wordmark, cut out of the splash screen, for the page. Their MIT license is in `DotNetSplash/THIRD-PARTY-NOTICES.txt`.
