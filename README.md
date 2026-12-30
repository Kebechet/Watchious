[!["Buy Me A Coffee"](https://www.buymeacoffee.com/assets/img/custom_images/orange_img.png)](https://www.buymeacoffee.com/kebechet)

# Watchious
[![Build](https://github.com/Kebechet/Watchious/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/Kebechet/Watchious/actions/workflows/build.yml)
[![watchOS canary](https://github.com/Kebechet/Watchious/actions/workflows/watchos-canary.yml/badge.svg?branch=main)](https://github.com/Kebechet/Watchious/actions/workflows/watchos-canary.yml)
![Last updated](https://img.shields.io/github/last-commit/Kebechet/Watchious/main?label=last%20updated)
[![Twitter](https://img.shields.io/twitter/url/https/twitter.com/samuel_sidor.svg?style=social&label=Follow%20samuel_sidor)](https://x.com/samuel_sidor)

> 💼 **Need a developer for a Blazor or .NET MAUI Blazor Hybrid app?** I wrote this package and contribute to .NET MAUI. [Contact me →](https://www.linkedin.com/in/samuel-sidor/)

**A .NET MAUI alternative for Wear OS and watchOS, using the Blazor rendering engine.**

Write your smartwatch app once in C# and Razor. Watchious renders it as **native** SwiftUI on Apple Watch
and native Compose on Wear OS (Samsung Galaxy Watch, Google Pixel Watch and others). Your C# runs **on
the watch itself** on both platforms, so the app keeps working without the phone. A Garmin watch, which can't run C#, shows an app
that runs [on the phone](docs/setup-garmin.md).

> ⚠️ **Status: preview.** The packages are on nuget.org (`Kebechet.Watchious.*`) and the template starts an app in
> three commands ("Try it" below), but the API can still change from one version to the next. The same Razor app runs as
> native UI on a real Apple Watch SE 3 (watchOS 27) and a Galaxy Watch7, and in the watchOS simulator and the Wear OS
> emulator; the watchOS device build passes App Store validation. Before you decide: [known limitations](#known-limitations) and
> [supported versions](#supported-versions). This README also records the design, the decisions made so far and the open questions.

## Why

- .NET MAUI does not target watches.
- .NET dropped watchOS in .NET 6, when Xamarin.iOS became .NET for iOS.
- So a .NET team that wants a watch app today writes it twice: once in Swift for Apple Watch and once in
  Kotlin for Wear OS.

Watchious copies the MAUI way of doing things (single project, app builder, dependency injection, platform
code in C#), so a MAUI developer feels at home. Its controls use SwiftUI's names, the vocabulary of watch UI,
which Compose for Wear OS largely shares.

**[Reference](https://kebechet.github.io/Watchious/):** every control and service of the newest version with its parameters, how each control
looks on both watches, and the code for it.

## Try it

For a first look you need only the .NET 10 or 11 SDK. The preview shows the app in the browser:

```bash
dotnet new install Kebechet.Watchious.Templates
dotnet new watchious -n MyWatchApp --platforms watchos
cd MyWatchApp
dotnet run -f net10.0
```

`--framework net11.0` makes an app on .NET 11, and the commands here then say `net11.0` too ([what differs](#net-11)). `--tests` adds a
project with [tests of its screens](#testing-an-app).

`--platforms` says which watches the app is for: `wearos`, `watchos`, or both, which is the default. What each needs:

- **Wear OS:** the `android` workload (`dotnet workload install android`), already for the restore, so also for the preview
  of an app that targets Wear OS. And a JDK (17 to 21), the Android SDK, and an emulator or a watch.
  [Setting up a Wear OS app](docs/setup-wearos.md) goes through it step by step, up to the app on your own watch.
- **watchOS:** a Mac with Xcode and its watchOS simulator, and on it .NET with the `ios` workload, and the `android` one too if
  the app also targets Wear OS, in the [versions](#supported-versions) that Watchious is tested with. From Windows the Mac builds
  the watch app over ssh. [Setting up an Apple Watch app](docs/setup-watchos.md) goes through it step by step, also from Windows
  and up to the app on your own watch.
  ⚠️ When .NET 11 is the newest SDK on that Mac, with workloads older than `11.101.2`, an app that targets
  `net10.0-watchos` needs a `global.json`: `dotnet new globaljson --sdk-version 10.0.404 --roll-forward latestFeature`.

The doctor checks all of that, on this computer and on the Mac, and says how to get what is missing. Run it first:

```bash
dotnet new install Kebechet.Watchious.Templates
dotnet new watchious -n MyWatchApp
cd MyWatchApp
dotnet msbuild -t:WatchiousDoctor -tl:off                                       # what is missing for this app
dotnet msbuild -t:WatchiousDoctor -tl:off -p:WatchiousRemoteMac=me@my-mac       # from Windows: on the Mac too
```

Then build and run the app:

```bash
dotnet run -f net10.0             # the preview, to debug the pages in a browser
dotnet run -f net10.0-android     # Wear OS: the emulator or a watch
dotnet run -f net10.0-watchos     # watchOS: the simulator, on a Mac
dotnet run -f net10.0-watchos -p:WatchiousRemoteMac=me@my-mac    # from Windows: built on the Mac, run in its simulator
```

On a watch, `dotnet run` asks which one when there are several, and shows the app's log until Ctrl+C:
[Running, logs and quick changes](#running-logs-and-quick-changes). `-p:WatchiousRemoteSshOptions="-i <key>"` passes ssh
options for the Mac. More in "Project and packaging". Where the logs are, and what to do about an error of the build: [Troubleshooting](docs/troubleshooting.md).
From a finished app to Google Play and the App Store: [Shipping to the stores](docs/shipping.md).

Two finished apps made this way are in [`demo/`](demo/): `DotNetSplash`, the .NET bot on MAUI's splash screen purple,
and `Breathing`, a guided breathing app that taps your wrist at each step. They build from the packages on nuget.org,
as your app does. [`samples/`](samples/) is for working on Watchious itself: it builds from this repository's sources
and shows every control and watch API.

## Known limitations

| Where | What doesn't work | What to do |
|---|---|---|
| Both | HTML, CSS, JavaScript, and Blazor component libraries made of them | Watchious's own [controls](#controls), or [a view of your own](#native-views) in SwiftUI and Compose |
| Both | A Tile or a Smart Stack card that looks different from Watchious's [cards](docs/system-integration.md#cards), or runs the app's code without opening it | [A Tile of your own in C#](docs/system-integration.md#a-tile-of-your-own-on-wear-os) for Wear OS, and [a widget of your own in Swift](docs/system-integration.md#a-widget-of-your-own-on-an-apple-watch) for the Apple Watch, which the build puts into the app |
| Both | A watch face drawn by the app's code | On Wear OS 6 and later [a face in Google's Watch Face Format](docs/system-integration.md#a-watch-face-for-wear-os), which shows the app's complications. Apple lets no app make a face |
| Apple Watch | A C# debugger on the watch and in the simulator | Debug the same pages in the preview or in [live mode](#preview-inspector-and-live-mode), and read the [log](#running-logs-and-quick-changes) |
| Apple Watch | Catching a `NullReferenceException`: a null dereference ends the app ([why](#platforms)) | Nullable warnings as errors, which the template turns on |
| Apple Watch | Sockets, so also WebSockets, on a real watch. The simulator has them | `HttpClient` |
| Apple Watch | C# that looks types up at run time (reflection) can fail | [What to write instead](#c-that-fails-only-on-an-apple-watch). The build warns |
| Apple Watch | Hot Reload in the app itself | The preview or live mode |
| Apple Watch | A build without a Mac | [A remote Mac](#project-and-packaging) or CI |
| Apple Watch | Watches before Series 9, Ultra 2 and SE 3, and watchOS before 27 | None |
| Apple Watch in an iPhone app | .NET for iOS can't put a watch app into an iPhone app yet, and .NET 12 will only take [one made with Xcode or already built](https://github.com/dotnet/macios/pull/27284) | An `Import` in the iPhone project builds the C# watch app and puts it in ([Companion apps](#project-and-packaging)) |
| Wear OS on .NET 10 | Hot Reload in the app itself ([`WATCHIOUS026`](docs/troubleshooting.md#watchious026)) | The preview, live mode or .NET 11 |
| Wear OS on .NET 11 | The app starts slowly on some 64-bit watches ([which](#net-11)) | .NET 10, until a .NET 11 update has the fix |

## Supported versions

| | Works with | Tested with |
|---|---|---|
| .NET SDK | 10 and 11 | `10.0.404` and `11.0.100` |
| .NET for iOS, for watchOS builds | 27.0 or newer. Another version than the tested ones gives a [warning](docs/troubleshooting.md#watchious003) | `27.2.10000` (.NET 10, workload set `10.0.404`), in the simulator and on a watch. `27.2.11039` (.NET 11), in the simulator |
| Xcode | The one that this .NET for iOS asks for | 27.2 |
| Apple Watch | Series 9, Ultra 2, SE 3 and newer, with watchOS 27 or newer | SE 3, and the simulators of the other sizes |
| Wear OS watch | Wear OS 3 (Android 11, API level 30) or newer | Galaxy Watch7, and the emulators of Wear OS 3 to 7 |
| Android API level that the app targets | 36 with .NET 10, 37 with .NET 11 | The same |
| Wear Compose, which comes with Watchious | Material 3 1.7.2 | The same |
| Your computer | Windows, macOS and Linux. A watchOS build needs a Mac with Apple silicon, also a remote one | Windows 11, macOS, Ubuntu 24.04 |

A [canary](https://github.com/Kebechet/Watchious/actions/workflows/watchos-canary.yml) tries every new .NET for iOS and Xcode with the watch
sample, betas included. Its badge at the top of this page is red when one of them breaks something.

## Updating Watchious

An app names Watchious's version in one place, and the SDK adds its packages in the same version:

```diff
-<Project Sdk="Kebechet.Watchious.Sdk/0.3.0-preview.1">
+<Project Sdk="Kebechet.Watchious.Sdk/0.3.1-preview.1">
```

⚠️ **No tool tells you about a new version:** `dotnet package update` and `dotnet package list --outdated` say that everything is up to date.
`dotnet package search Kebechet.Watchious.Sdk --prerelease --exact-match` lists the versions, and [the changelog](CHANGELOG.md)
says what changed. While Watchious is in preview, a new version can need changes in the app: the changelog lists them first.

Change these too, when the solution has them ([`WATCHIOUS022`](docs/troubleshooting.md#watchious022) or `NU1107` reports one that you forgot):

- the `Kebechet.Watchious.*` entries in `Directory.Packages.props` (Central Package Management);
- the `Version` of `Kebechet.Watchious.Testing` in a test project;
- the `Version` of the `Import` in an iPhone app that has the watch app inside.

`dotnet new update` updates the template for the next app.

## Support

- **Fixes:** while Watchious is at `0.x`, only the newest version gets them. A fix is a new version. Earlier versions stay on
  nuget.org as they are.
- **Changes of the API:** while Watchious is at `0.x`, any version may change or remove something, and
  [the changelog](CHANGELOG.md) says what an app has to do. From `1.0` on, Watchious follows
  [semantic versioning](https://semver.org): an update breaks an app only when it is a new major version.
- **Security:** [how to report a vulnerability](SECURITY.md) without telling everybody.
- **Bugs and questions:** [an issue](https://github.com/Kebechet/Watchious/issues/new/choose).

New versions of what Watchious builds on:

| When this comes out | It is tried by | The aim |
|---|---|---|
| .NET for iOS | The [canary](https://github.com/Kebechet/Watchious/actions/workflows/watchos-canary.yml), every Monday. When it passes, a pull request adds the version to the tested ones | Until then a build with it gives the warning [`WATCHIOUS003`](docs/troubleshooting.md#watchious003). A Watchious version without the warning follows within two weeks |
| Xcode and watchOS | The canary, betas included, before there is a .NET for iOS for that Xcode | A Watchious version within a month after that .NET for iOS, and before the App Store asks for that Xcode |
| The next .NET, each November | The canary, from its first preview on | A Watchious version within a month |
| Wear OS, Android's next API level, Wear Compose | Weekly pull requests with the new libraries. Each pull request runs on emulators of Wear OS 4 and 7 | A Watchious version before Google Play asks apps to target that API level |

These are aims, not promises: one person maintains Watchious. An issue says what is in the way when one takes longer.

## How it works

Blazor's component model does not depend on HTML. Its `Renderer` diffs the component tree and emits
batches of changes. Blazor in the browser applies them to the DOM, while Blazor Server sends them over
the network. Watchious applies them to native watch UI:

```
Shared Razor components (<VStack>, <Label>, <Button>, <List>...)
        |  Watchious renderer (a Blazor Renderer), running on the watch
        v
binary patches of what changed (create / update / insert / remove / move node, set event)
        |  JNI on Wear OS / exported C functions on watchOS
        v
native host that turns the changes into a live view tree
   Wear OS -> Compose for Wear OS (Kotlin)      watchOS -> SwiftUI (Swift)
        ^
taps, crown and rotary input -> back into Blazor's dispatcher
```

Each Watchious control is a typed C# description of a native control, not a wrapper around a control
object. SwiftUI and Compose are declarative, so there is no button object to hold, only a description
to render. Because the controls are real SwiftUI and Compose controls, apps get native look,
accessibility (VoiceOver / TalkBack), crown and rotary scrolling and always-on display mode from the
platform.

App startup mirrors `MauiProgram.cs`:

```csharp
public static class WatchiousProgram
{
    public static WatchiousApp CreateWatchiousApp()
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.UseWatchiousApp<App>();
        builder.Services.AddSingleton<IWorkoutService, WorkoutService>();
        return builder.Build();
    }
}
```

Any page or service can inject `ILogger<T>`. [`dotnet run`](#running-logs-and-quick-changes) shows the lines on every
platform. On Wear OS they go to logcat, on watchOS to Apple's unified log, in the preview and live mode to the console
([how to read each](docs/troubleshooting.md#where-the-logs-are)), and the [inspector](#preview-inspector-and-live-mode) shows them next to
its patches. ⚠️ `Console.WriteLine` is no replacement on an Apple Watch: only `dotnet run` shows it there. A Debug build logs from `Debug`, a Release build from
`Information`; `builder.Logging` changes the levels and adds providers, as `MauiAppBuilder.Logging` does.

A page uses SwiftUI's control names with Blazor-style events, binding and `@page` routes (API shape not final):

```razor
@page "/workout/{ExerciseId:int}"
@inject INavigation Navigation

<VStack>
    <Label Style="TextStyle.Title">@exercise.Name</Label>
    <Label>@reps reps</Label>
    <Toggle Text="Warm-up" @bind-IsOn="isWarmup" />
    <Button Text="+1" OnClick="() => reps++" />
    <Button Text="Next" OnClick="GoToNextAsync" />
</VStack>

@code {
    private Task GoToNextAsync() => Navigation.GoToAsync(Routes.Workout(exerciseId: ExerciseId + 1));
}
```

`Routes.Workout(...)` is generated from the `@page` directive by a source generator, so navigation is
checked by the compiler instead of relying on raw strings. The pages form a stack shown with each platform's
own navigation: SwiftUI's `NavigationStack` with its back button and edge swipe on watchOS, swipe-to-dismiss and
the back button on Wear OS. Pages below the top one keep their state, and ignore a tap that reaches them once
another page covers them: the second tap of a double tap on a button that opens a page, which the watch delivers
before the new page is on its screen, opens it only once.

### More ways to navigate

```razor
@* An object for the page's [Parameter] of the same name, next to the values in the route. *@
<NavigationLink Text="@exercise.Name" Route="@Routes.Exercise()" Parameters="@(new Dictionary<string, object?> { ["Exercise"] = exercise })" />
```

```csharp
await Navigation.GoToAsync(Routes.Exercise(), new Dictionary<string, object?> { ["Exercise"] = exercise });

// What the page passes to Navigation.GoBackWithResultAsync(...), or null when the user goes back without choosing.
unit = await Navigation.GoToForResultAsync<string>(Routes.Unit()) ?? unit;
```

| Route | As in MAUI's Shell |
|---|---|
| `/detail?id=5` | fills the page's `[Parameter]` properties of these names |
| `//home` | makes the page the root of the stack, in place of all others: the end of an onboarding or a sign-in |
| `..`, `../..` | goes back, once or twice |
| `../next` | opens the page in place of the one on top |

- The generated helpers fit in: `$"/{Routes.Home()}"`, `$"..{Routes.Next()}"`, `$"{Routes.Detail()}?id=5"`.
- A query string takes the types of a route's parameters, `DateOnly`, `TimeOnly`, and all of them nullable. A name that the page
  doesn't have is ignored; a value that doesn't fit throws. Blazor's `[SupplyParameterFromQuery]` doesn't work here, as it reads the
  one address of a browser: use `[Parameter]` alone.
- `INavigation.Navigating` is raised before another page is on top, with the current and the target route, and `args.Cancel()` stops
  that. When the user goes back with the watch's own button or swipe, the screen shows it already, and a cancelled page comes back:
  on watchOS scrolled to its top. A page that wants to be [asked before](#keeping-the-user-on-a-page) says so itself.
- An event handler that awaited something navigates only while its page, or one it opened itself, is still on top. So two taps on a
  button that does `await SaveAsync(); await Navigation.GoToAsync(...)` open one page, though they save twice: set `IsEnabled` to
  avoid that. Work that goes on after its handler has ended, such as a timer, can navigate at any time.
- ⚠️ A page that got an object, or that another one waits for, isn't [brought back](#the-apps-lifetime) after the watch ended the
  app, nor are the pages above it: a route can be stored, an object can't.

### Keeping the user on a page

A page that inherits `PageBase` decides what the watch's own ways back do: the back button and the edge swipe on watchOS, the
swipe and the back button on Wear OS. With MAUI's `IsBackEnabled`, a sleeve that brushes over the watch doesn't close the page
of a running workout. It then needs a button that does:

```csharp
IsBackEnabled = false;
```

An editor can ask first, in MAUI's `OnBackButtonPressed`, which is asynchronous here. True keeps the page:

```csharp
protected override async Task<bool> OnBackButtonPressedAsync()
{
    if (!hasChanges)
    {
        return false;
    }

    var isDiscarded = await Dialogs.DisplayAlertAsync("Discard changes?", "The note isn't saved.", "Discard", "Keep");
    return !isDiscarded;
}
```

- On **Wear OS** the page follows the finger and slides back when it stays.
- On **watchOS** a page that overrides `OnBackButtonPressedAsync` has no edge swipe, because SwiftUI doesn't ask before it. Its back
  button does. ⚠️ With a [toolbar item](#toolbar-items) in `TopLeading`, which takes the back button's place, such a page has no way back but
  the app's own.
- `Navigation.GoBackAsync()` closes the page in any case, without asking.
- The first page isn't asked, as there is nothing to go back to. With `IsBackEnabled = false` it keeps Wear OS from closing the app.
  Pressing the crown or the home button always leaves the app.
- A page that [shows its error](#errors) can always be left.

The Counter sample's Navigation page opens one of each.

### Modal pages

A task of its own, such as an onboarding, a sign-in or an editor, opens as a modal page, with MAUI's names:

```csharp
await Navigation.PushModalAsync(Routes.Setup());

// What the page passes to Navigation.GoBackWithResultAsync(...), or null when the user closes it.
goal = await Navigation.PushModalForResultAsync<int?>(Routes.Goal()) ?? goal;

// From any of its pages: closes the modal page and those that were opened on it.
await Navigation.PopModalAsync();
```

- On **watchOS** it comes up as a sheet with a close button. `GoToAsync` opens the next step in the same sheet, with a back button.
  A swipe doesn't close a sheet.
- On **Wear OS** it looks and closes like any other page, with a swipe or the back button, as
  [Google's guidelines](https://developer.android.com/docs/quality-guidelines/wear-app-quality) expect of almost every screen.
- `IsBackEnabled = false` takes the close button away, and a page that overrides `OnBackButtonPressedAsync` is asked when the user
  taps it, just as [other pages](#keeping-the-user-on-a-page).
- ⚠️ A [toolbar item](#toolbar-items) in `TopLeading` takes the close button's place on the sheet's first page, and then has to
  close the page itself.
- `Stack` has the modal pages among the others and `ModalStack` only them. `GoBackAsync` closes the page on top, modal or not, and
  `GoBackToRootAsync` all but the first.
- `../next` on a modal page puts the next one in its place, in the same sheet.
- A page that is opened while a [dialog](#dialogs) waits for its answer comes up after that on watchOS.

### Page titles

A page that inherits `PageBase` has MAUI's `Title`:

```razor
@inherits PageBase

@code {
    protected override void OnInitialized() => Title = "Workouts";
}
```

- **watchOS** shows it large above the content of the first page, and small under the clock on a page that was opened from another, as
  SwiftUI's `navigationTitle`. A long one there runs along.
- **Wear OS** has no title bar, so it follows Material: the title is the header above the content of the page's `List` or
  `ScrollView`, and scrolls away with it. ⚠️ A page without one of these shows no title, because the clock has its place.
- A change of `Title` changes the shown one. A screen reader reads it as a heading.
- `Wear.TimeText` still puts a text before the clock, on Wear OS only.

### When a page appears

A page below the top one stays as it is, so `OnInitialized` runs only once. To load again what another page may have changed,
a page inherits `PageBase` and overrides MAUI's `OnAppearing`:

```razor
@page "/goals"
@inherits PageBase
@inject GoalStore Goals

<List>
    @foreach (var goal in goals)
    {
        <NavigationLink @key="goal.Name" Text="@goal.Name" Value="@goal.Value" Route="@Routes.Goal(name: goal.Name)" />
    }
</List>

@code {
    private IReadOnlyList<Goal> goals = [];

    protected override async Task OnAppearingAsync() => goals = await Goals.LoadAsync();
}
```

| Method | Called when the page |
|---|---|
| `OnAppearing`, `OnAppearingAsync` | is on top of the stack: after it was opened (`OnInitialized` comes first), and each time the page above it was closed, by `GoBackAsync` or natively |
| `OnDisappearing`, `OnDisappearingAsync` | isn't any more: another page was opened, or it was closed |

- The page that leaves the top is called first, so the page below finds what it saved in `OnDisappearing`.
- They work like Blazor's own pairs: the page is drawn again afterwards, and an exception shows as the page's error. What
  `OnAppearing` loads without an `await` is there when the page is first drawn.
- ⚠️ A dialog doesn't cover its page, and neither does the app going to the background: for that there is `IAppLifecycle`.
- ⚠️ A page that throws is disposed without `OnDisappearing`. Release in `Dispose` what must not live on.
- `INavigation.Navigated` tells code outside the pages, such as a service, that another page is on top. It comes before the
  pages' own methods.

The Counter sample's Goals page and the page that it opens use them.

### Opening a page from outside the app

A notification opens a page with its `Route`:

```csharp
await Notifications.ShowAsync(new LocalNotification(1, "Rest is over", NotifyTime: DateTimeOffset.Now.AddMinutes(2))
{
    Route = Routes.Workout(exerciseId: 5),
});
```

The app goes back to its root page and opens that page on top of it, also when the tap starts the app. A page that is on
top already stays as it is. To do something else first, such as a sign-in, register an `ILaunchRouteHandler`.

| From | Wear OS | watchOS |
|---|---|---|
| A notification | `Route` | `Route` |
| A running workout | `AddWatchiousHealth(options => options.WorkoutRoute = Routes.Workout())` | watchOS brings the app back as it was |
| A link | `[IntentFilter]` on the `MainActivity`; `myapp://detail/7` and `https://example.com/detail/7` both open `/detail/7` | the same links; `<WatchiousUrlScheme>myapp</WatchiousUrlScheme>` declares the app's scheme |
| Your own Android code, such as a [Tile](docs/system-integration.md#a-tile-of-your-own-on-wear-os) | an intent with the extra `WatchiousActivity.RouteExtra` | |

⚠️ Another app can send a route too, and its query string can fill any `[Parameter]` of the page, so a page checks its parameters
like any other input. Watchious ignores a route that isn't one of the app's pages.

To try a route: `adb shell am start -n <app>/<activity> --es watchious_route /detail/7` on Wear OS,
`-p:WatchiousLaunchArguments=--watchious-route=/detail/7` with `-t:Run` on watchOS (a Debug build), and `?route=/detail/7` in the
preview's address.

## Platforms

| Platform | Watches | Where your C# runs | Native host |
|---|---|---|---|
| **Wear OS** | Samsung Galaxy Watch4 and newer, Google Pixel Watch, other Wear OS watches. Minimum Wear OS 3 (Android API 30). | On the watch, via .NET for Android | Compose for Wear OS, written in Kotlin |
| **watchOS** | Apple Watch Series 9 / Ultra 2 / SE 3 and newer, on watchOS 27+ (the `arm64` watches). Older `arm64_32` watches are not supported. | On the watch, compiled by NativeAOT into a static native library | SwiftUI, written in Swift |

> ⚠️ **.NET does not support watchOS.** Watchious makes it run itself: NativeAOT compiles the C# into a
> static native library, which is linked into a SwiftUI watch app, and Swift and C# talk through exported C
> functions. NativeAOT already does this on iOS and tvOS on the same `arm64` CPU, and since watchOS 26 Apple
> Watch Series 9 / Ultra 2 and newer use `arm64` as well. This works on a real Apple Watch SE 3.

> ⚠️ **On a real Apple Watch, a null dereference in C# ends the app** instead of throwing
> `NullReferenceException`. watchOS stops any app that installs a handler for a fatal signal ("sigaction on
> fatal signals is not supported"), which is how the .NET runtime turns memory faults into exceptions, so
> Watchious keeps the runtime from installing it (`platforms/watchOS/Host/FatalSignals.c`). The watchOS
> simulator behaves the same way.

> ⚠️ NativeAOT has no managed (C#) debugger on Apple platforms. On Apple Watch, debugging means logs and
> Xcode's native debugger.

**Garmin watches** can't run C# at all (https://github.com/Kebechet/Watchious/issues/1). With the optional package
`Kebechet.Watchious.Garmin` the app runs in the app of an Android phone, and the watch shows its pages as native menus: rows with texts, buttons,
switches and lists to pick from, without layouts, images and watch APIs. [A Garmin watch](docs/setup-garmin.md) says how.
⚠️ Not tried on a real watch yet.

### C# that fails only on an Apple Watch

NativeAOT compiles the app ahead of time and leaves out the code that nothing seems to use. C# that finds its types at run
time (reflection) can work in the preview and on Wear OS and fail only on an Apple Watch. So the SDK reports such code in every
build, the ones on Windows included, with the warnings `IL2026`, `IL3050` and others that start with `IL2` or `IL3`. Fix
them all: whether such code works on the watch depends on what else the app uses, and it can fail without an error.

| Code | On an Apple Watch | Instead |
|---|---|---|
| `JsonSerializer.Serialize(goal)` | ⚠️ can write `{}`, without an error | `Serialize(goal, AppJsonContext.Default.Goal)` |
| `JsonSerializer.Deserialize<Goal>(json)` | can throw `NotSupportedException`, for example for a record | `Deserialize(json, AppJsonContext.Default.Goal)` |
| `http.GetFromJsonAsync<Goal>(url)` | the same | `GetFromJsonAsync(url, AppJsonContext.Default.Goal)` |
| `<DynamicComponent Type="typeof(MyPart)" />` | throws: the component's constructor isn't there | `@switch` with the components as normal markup |
| `Activator.CreateInstance(type)`, `Type.GetType(name)`, `MakeGenericType` | can throw or return null | `new`, `typeof`, a dictionary of factories |

`AppJsonContext` is one class in the app that names each type it reads or writes:

```csharp
[JsonSerializable(typeof(Goal))]
[JsonSerializable(typeof(List<Plan>))]
internal sealed partial class AppJsonContext : JsonSerializerContext;
```

Blazor's components, parameters, `[Inject]` and cascading values work as usual.

An Apple Watch also has no network for .NET's own sockets, though the simulator does. The watchOS build of an app warns when
its code creates a `ClientWebSocket`, a `SocketsHttpHandler` or a class of `System.Net.Sockets`
([`WATCHIOUS023`](docs/troubleshooting.md#watchious023)). `HttpClient` works, whether the app creates it with `new` or gets it
through `AddHttpClient`. The build warns the same way about [an iPhone API that a watch doesn't have](#apples-and-googles-own-apis).

- **Another project of the solution** with a part of the app's code, such as a Razor library, needs
  `<IsAotCompatible>true</IsAotCompatible>` to report the same.
- ⚠️ **Only the watchOS build looks inside NuGet packages.** It reports a package it can't follow with `IL2104` or `IL3053`,
  always as a warning, also in an app with `TreatWarningsAsErrors`. The `IL2104` for `Microsoft.AspNetCore.Components` is
  in every build and harmless.
- **A null dereference** ends the app on an Apple Watch (above), so the template's apps have
  `<WarningsAsErrors>$(WarningsAsErrors);nullable</WarningsAsErrors>`: a possible one fails the build. Add it to an app made with
  an earlier template.

## Controls

✅ = built. [How each one looks on both watches](https://kebechet.github.io/Watchious/controls.html), with its parameters, is in the reference.
The editor says what each control and parameter is for too, also in a `.razor` file: point at its name. The same goes for the
[watch APIs](#watch-apis).

| Watchious (SwiftUI's names) | watchOS (SwiftUI) | Wear OS (Compose) |
|---|---|---|
| ✅ `VStack` / `HStack` | `VStack` / `HStack` | `Column` / `Row` |
| ✅ `ZStack` (views on top of each other) | `ZStack` | `Box` |
| ✅ `Grid` and its `GridRow`s (cells in columns) | `Grid`, with MAUI's `ColumnDefinitions` | a `Layout` of its own |
| ✅ `Spacer` (takes the free space) | `Spacer` | `Spacer` with a `weight` |
| ✅ `ViewThatFits` (the first child there is room for) | `ViewThatFits` | a `Layout` of its own |
| ✅ `ScrollView`, also [to the side](#rows-that-scroll-to-the-side) | `ScrollView` | `Column` with rotary scrolling, or a `Row` |
| ✅ `List` | `List` | `TransformingLazyColumn` |
| ✅ `Virtualize` ([a `List`'s rows for many items](#long-lists)) | rows of the `List` | items of the `TransformingLazyColumn` |
| ✅ `TabView` and its `Tab`s (pages above each other or side by side) | `TabView` with `.verticalPage` or `.page` | `VerticalPager` / `HorizontalPager` with Material's page indicator |
| ✅ `Section` (rows of a `List` with a header and a footer) | `Section` | `ListHeader` for the list's first row, else `ListSubHeader`; the footer is small text |
| ✅ `SwipeView` and its `SwipeItem`s ([actions beside a row](#actions-beside-a-row) of a `List`) | `.swipeActions` | `SwipeToReveal` |
| ✅ `LabeledContent` (a text and its value) | `LabeledContent` | the same as a row of texts |
| ✅ `NavigationLink` (a row that opens a page) | `Button` with a chevron | tonal `Button` with a chevron, the value below its text |
| ✅ `Card` (what belongs together, with a title, a time and a picture) | a row of the `List`, or a platter that looks like one | `Card` with the content of a `TitleCard` |
| ✅ `Label` | `Text`, also with a date or a timer | `Text` |
| ✅ `Button` | `Button` | `Button`, or `CompactButton` |
| ✅ `IconButton` (a round button with an icon) | `Button` with a circle as its shape | `IconButton` |
| ✅ `Toggle` (with a `Text` label) | `Toggle` | `SwitchButton` |
| ✅ `CheckBox` ([a row to check](#check-boxes-and-radio-buttons)) | `Button` with a checkmark | `CheckboxButton`, or `SplitCheckboxButton` |
| ✅ `RadioButton` in a `RadioButtonGroup` (one of a few options) | `Button` with a checkmark | `RadioButton`, or `SplitRadioButton` |
| ✅ `RadioButtonGroup` (its `RadioButton`s are rows or controls of what it is in) | nothing | nothing |
| ✅ `Image` (app images, `https` addresses, bytes, `Aspect`, `TintColor`, and system icons) | `Image`, `Image(systemName:)` for SF Symbols | `Image`, `Icon` for Material icons |
| ✅ `Rectangle`, `RoundRectangle`, `Ellipse`, `Arc`, `Line` and `Path` ([shapes](#shapes) with a fill and an outline) | a `Shape` of its own | a `Spacer` that draws the same outline |
| ✅ `GraphicsView` ([a picture that C# draws](#drawing-with-c)) | `Canvas` | a `Spacer` that draws the same |
| ✅ `Chart` ([values as lines, bars and points](#charts)) | `Canvas` | a `Spacer` that draws the same |
| ✅ `LineMark`, `AreaMark`, `BarMark`, `PointMark` and `RuleMark` (what a `Chart` shows) | a part of the chart | a part of the chart |
| ✅ `Map`, `Pin` and `Polyline` ([a map](#maps), in a package of its own) | `Map` with `Marker`s and `MapPolyline`s | Google's `MapView` with pins and lines on it, or without its streets a sketch |
| ✅ `ProgressView` | `ProgressView`, also with a timer | `CircularProgressIndicator` / `LinearProgressIndicator` |
| ✅ `Picker` ([one of several options](#pickers)) | `Picker`: a wheel, or in a `List` a row that opens the options | `Picker`, which the crown turns once it is touched, or in a `List` a `Button` that opens the options |
| ✅ `PickerGroup` (several `Picker`s beside each other) | `HStack` with a `Picker` wheel each | a row of `Picker`s, of which the crown turns the one touched last |
| ✅ `DatePicker` ([a day](#dates-times-and-durations)) | a `Button` that opens the wheels of a `DatePicker` | a `Button` that opens Material's `DatePicker` |
| ✅ `TimePicker` ([a time of day](#dates-times-and-durations)) | a `Button` that opens the wheels of a `DatePicker` | a `Button` that opens Material's `TimePicker` |
| ✅ `DurationPicker` ([how long something takes](#dates-times-and-durations)) | a `Button` that opens a `Picker` wheel for each unit | a `Button` that opens the wheels of Material's `TimePicker` |
| ✅ `Slider` (a value as a bar with − and +) | `Slider` | `Slider`, which the crown turns too |
| ✅ `Stepper` (a value between − and +) | `Stepper` | `Stepper` on a page of its own, else the same buttons in a row |
| ✅ `DigitalCrownRotation` (the crown turns a value) | `.digitalCrownRotation` on its content | its content with `onRotaryScrollEvent` |
| ✅ `TextField` ([a line of text](#text-input)) | `TextField` / `SecureField` | `BasicTextField` with the system keyboard, or the system's full-screen input |
| ✅ `Editor` (a text of several lines) | `TextField` with a vertical axis under the drawn text | `BasicTextField` of several lines |
| ✅ `Gauge` (a value in a range) | `Gauge` | `CircularProgressIndicator` / `LinearProgressIndicator` with the gauge's texts |
| ✅ `ToolbarItem` (an action of the page) | `ToolbarItem` in the bars at the top and bottom | `EdgeButton`, and rows of `IconButton` / `CompactButton` around the content |
| ✅ `ErrorBoundary` ([keeps the rest of a page](#errors) when a part of it fails) | its content, or its `ErrorContent` | the same |
| ✅ `NativeView` ([a view of the app's own](#native-views), experimental) | the app's SwiftUI view | the app's composable |
| ✅ `Wear.TimeText` (Wear OS only) | nothing | `TimeText` on the screen's top edge |
| ✅ `Wear.CurvedText` (Wear OS only) | nothing | `curvedText` along the screen's bottom edge |
| ✅ `Apple.NowPlayingView` ([the watch's own media controls](#music-and-podcasts), watchOS only) | `NowPlayingView` | nothing |
| ✅ `AppleSignInButton` ([Sign in with Apple](#accounts-of-apple-and-google), watchOS only, in `Kebechet.Watchious.Authentication`) | `WKInterfaceAuthorizationAppleIDButton` | nothing |

The build stops at a control or a parameter that doesn't exist, and names the one that was probably meant
([`WATCHIOUS037`](docs/troubleshooting.md#watchious037)).

> ⚠️ **SwiftUI's `Text` is `Label` in Watchious.** Razor reserves the `<text>` tag, in any casing, inside `@if`
> and `@foreach` blocks: there a `<Text>` component would fail to compile or quietly turn into plain markup, which
> the Razor team keeps by design (https://github.com/dotnet/razor/issues/12620). So the text control keeps MAUI's
> name. Its content is the text, as in SwiftUI: `<Label>Count: @count</Label>`.

Every control but `Section`, `RadioButtonGroup`, `Virtualize`, `SwipeView`, `SwipeItem`, `Tab`, `GridRow`, `Spacer`, `ToolbarItem` and the ones of one watch (the `Wear` and `Apple` namespaces) has the properties of MAUI's views,
under MAUI's names, and they look the same on both watches and in the preview:

| Property | What it does |
|---|---|
| `Margin` | Space around the control: `Margin="8"`, `Margin="@(new(8, 4))"` (left and right, above and below) or `@(new(1, 2, 3, 4))` (left, top, right, bottom) |
| `Padding` | Space inside a `VStack`, `HStack`, `ZStack`, `Grid`, `ScrollView` or `DigitalCrownRotation`, written like a `Margin` |
| `WidthRequest`, `HeightRequest` | The control's size, with its padding and without its margin. It is never larger than the space there is |
| `MinimumWidthRequest`, `MinimumHeightRequest` | The least size; the control still grows with its content |
| `IsVisible` | `false` takes the control and its place off the screen. Unlike with `@if`, the components in it stay, with their fields |
| `IsEnabled` | `false` disables the control and every one in it |
| `Opacity` | From 0, which can't be seen but keeps its place, to 1 |
| `Scale`, `Rotation`, `TranslationX`, `TranslationY` | Draws the control larger or smaller, turned clockwise by degrees around its middle, or away from its place, as in MAUI. It takes touches where it is drawn, and its place in the layout stays as it is |
| `OnTapped`, `NumberOfTapsRequired`, `OnLongPressed`, `OnSwiped` | [Taps, long presses and swipes](#taps-long-presses-and-swipes) |
| `InputTransparent` | `true` lets touches through the control and every one in it |
| `IsPrivate` | `true` hides the control [on the always-on screen](#the-always-on-screen) |
| `IsPlaceholder` | `true` shows [grey shapes in place of its content](#placeholders-while-a-page-loads) |
| `Animation`, `Transition`, `RepeatingAnimation` | How the control gets to its next look, how it comes and goes, and [what it does again and again](#animations) |
| `BackgroundColor`, `Background` | A color or one of MAUI's brushes. The brush wins |

- A control that is smaller than its size sits in the middle of it.
- The background is a rectangle behind the control, inside its margin. A `Button`, `Card`, `Toggle`, `CheckBox`, `RadioButton`, `Slider`, `TextField` and `Editor` have a shape of
  their own, and their background fills that, such as the capsule of a button. Their
  text and that of a `Label` or any picker turns white or black, whichever can be read on it, unless a `TextColor` says otherwise.
- [The rows of a `List`](#the-rows-of-a-list) have a shape on an Apple Watch, which any control's background fills.
- The controls on a Wear OS screen's edges have `IsVisible`, and `ToolbarItem` has `IsEnabled` too.

```razor
<VStack Padding="@(new(12, 8))" BackgroundColor="Colors.DarkSlateBlue">
    <Label Margin="4">Set 3 of 5</Label>
    <Button Text="Start" BackgroundColor="Colors.Red" IsEnabled="isReady" OnClick="Start" />
</VStack>
```

The Counter sample's Properties page has switches for some of them. MAUI's `HorizontalOptions` and `VerticalOptions`
(`LayoutOptions.Start`, `Center`, `End`, `Fill`) say where a control sits in the space its parent gives it, with MAUI's rules:

- A `VStack` places a child by its `HorizontalOptions` within the stack's own width, and so do a `ScrollView` and a
  `List` row; an `HStack` places a child by its `VerticalOptions` within the row's height. A stack ignores the options
  along its own direction.
- A `VStack` spans the width it is given, as MAUI's default `Fill` does, unless it is in an `HStack` or its own `Start`,
  `Center` or `End` keep it as wide as its widest child. In an `HStack` it gets the width its siblings leave.
- When the children of an `HStack` don't fit next to each other, the narrow ones keep their width and the others share the
  rest, so a long text wraps.
- A page without a `List` or `ScrollView` puts its content in the middle of the screen. There a control is placed by
  both options, and each one with `VerticalOptions` gets an equal share of the height the others leave, so `Start` puts
  it at the top and `End` at the bottom.
- `Start`, `Center` and `End` keep a control's own size; a long text still wraps. `Fill` stretches a `VStack`,
  `Button`, `TextField`, `Editor` or labeled `Toggle`, `CheckBox` or `RadioButton` across the width; any other control sits centered, and nothing but a `ZStack`
  stretches vertically. A linear `ProgressView` always spans the width.
- Without options a control keeps its place: centered, with buttons, text fields, labeled toggles and linear progress
  views across the width of a vertical stack. In a `List` row each platform keeps its own place: leading on watchOS,
  centered on Wear OS.

```razor
<VStack>
    <Button Text="Left" HorizontalOptions="LayoutOptions.Start" />
    <Button Text="Wide" HorizontalOptions="LayoutOptions.Fill" />
</VStack>
```

The Counter sample's Layout page shows each of them.

For more than rows and columns there are four other containers, which work the same on both watches and in the preview:

```razor
<Grid ColumnDefinitions="*,*">
    <GridRow><Label>142 bpm</Label><Label>5:12</Label></GridRow>
    <GridRow><Label>3.4 km</Label><Label>318 kcal</Label></GridRow>
</Grid>
<ZStack>
    <ProgressView Style="ProgressViewStyle.Circular" Value="0.7" />
    <Label>70%</Label>
</ZStack>
<Spacer />
<Button Text="Pause" OnClick="Pause" />
```

- A `ZStack` is as large as its largest child, and places each one within that by both options, centered without them. The last one
  is on top. `Fill` in its own options makes it as wide as there is space, and on a page that doesn't scroll as high as its share.
  A `VStack` in it is only as wide as its content.
- A `Grid` puts the cells of its `GridRow`s in columns, and places each within its column and row by both options. A child that
  isn't a `GridRow` spans all columns. `ColumnDefinitions` are MAUI's: a width (`40`), `Auto` for the widest cell's, which is also what a
  column without a definition has, or a share of the rest (`*`, `2*`). With a share the grid spans the width, unless its own options
  keep it as wide as its cells want. `ColumnSpacing` and `RowSpacing` set the gaps.
- A `Spacer` takes the space that the others leave: the width in an `HStack`, the height in a `VStack` and on a page that doesn't
  scroll, both of which then are as large as they can be. Several share it equally. Where there is no end to the space, as in a
  `ScrollView`, it is only as high as its `MinLength`, and a `List` leaves it out. Beside one in an `HStack` a `Button` is only as
  wide as its content.
- A `ViewThatFits` shows the first of its children that fits, as wide as it is without wrapping its texts, and the last one if none
  does: `<ViewThatFits><Label>142 bpm</Label><Label>142</Label></ViewThatFits>`. With `Axes="Axes.Vertical"` only the height counts,
  so texts may wrap. All of its children stay alive with their fields, and only the one that is shown can be seen, tapped or heard.

The Counter sample's Dashboard page, which its Layout page opens, uses all four.

A `Label` has a `Style`, which is one of the watch's own:

| `TextStyle` | Apple Watch | Wear OS |
|---|---|---|
| `Display` | `largeTitle` | `displayLarge` |
| `LargeTitle` | `title2` | `displayMedium` |
| `Title` | `title3` | `titleMedium` |
| `Headline` | `headline` | `titleSmall` |
| `Body`, the default | `body` | `bodyMedium` |
| `Caption` | `caption` | `bodySmall` |
| `Footnote` | `footnote` | `bodyExtraSmall` |
| `LargeNumeral` | 50 points | `numeralLarge` |
| `Numeral` | `largeTitle` | `numeralMedium` |
| `SmallNumeral` | `title2` | `numeralSmall` |

In the last three every digit is equally wide, so a timer or a heart rate doesn't jump when it changes. MAUI's parameters do the
rest, and look the same on both watches and in the preview:

| Parameter | What it does |
|---|---|
| `TextColor` | A color, or one of the theme's (`ThemeColors.Error`) |
| `FontSize` | Replaces the size of the `Style`. It grows with the text size the user picked in the watch's settings, as the styles do |
| `FontFamily` | [A font of your own](#fonts-of-your-own), by its name |
| `FontAttributes` | `Bold`, `Italic`, or both: `FontAttributes.Bold \| FontAttributes.Italic` |
| `LineBreakMode` | `WordWrap` goes on in the next line. `HeadTruncation`, `MiddleTruncation` and `TailTruncation` keep one line, with a "…" there |
| `MaxLines` | The most lines for `WordWrap` and `TailTruncation`; a longer text ends with "…" |
| `TextDecorations` | `Underline`, `Strikethrough`, or both |
| `HorizontalTextAlignment` | `Start`, `Center` or `End`, in the whole width |

```razor
<Label Style="TextStyle.LargeNumeral" TextColor="Colors.Orange">@heartRate</Label>
<Label MaxLines="2" HorizontalOptions="LayoutOptions.Start">@exercise.Name</Label>
<Button Text="Stop" TextColor="Colors.Red" FontAttributes="FontAttributes.Bold" OnClick="Stop" />
```

- A `Button`'s text has the first five of them.
- A `Label` is as wide as its text, and the lines of a long one are aligned as the `Label` is placed: centered, or to the side its
  `HorizontalOptions` put it. With a `HorizontalTextAlignment` it spans the width, as MAUI's does, unless it is in an `HStack` or has
  a `WidthRequest`.

The Counter sample's Text page shows all of it.

### Fonts of your own

A font file (`.ttf` or `.otf`) goes into the app project's `Resources/Fonts`, and `ConfigureFonts` gives it a name, as in MAUI:

```csharp
builder.ConfigureFonts(fonts => fonts.AddFont("Inter-Regular.ttf", "Inter"));
```

```razor
<Label FontFamily="Inter" Style="TextStyle.Title">Morning run</Label>
<Button Text="Start" FontFamily="Inter" OnClick="Start" />
```

- `FontFamily` is the name from `ConfigureFonts` or the file's name without its extension. `Label`, `Button` and
  `NavigationLink` have it. The other controls keep the watch's font.
- The text keeps the size of its `Style` or `FontSize`, and grows with the text size the user picked in the watch's settings.
- One file is one weight. For a real bold, add the bold file under a name of its own and use that. `FontAttributes` make a
  regular font bold or italic on Wear OS and in the preview. ⚠️ An Apple Watch draws only what the font's own files have.
- A font that the app doesn't have, or a file that isn't a font, shows as the watch's own font, and the
  [log](#running-logs-and-quick-changes) says so.
- ⚠️ The whole file goes into the app, and one with the letters of many languages has several hundred KB. A tool such as
  fontTools' `pyftsubset` leaves only the letters you need: all the languages of your app, also of the texts that your users
  write.
- Check that the font's license allows it in an app.

The Counter sample's Text page has a label in Bebas Neue.

### Times and timers

A time that changes by itself needs no `PeriodicTimer`. The page gives a `Label` or a `ProgressView` the dates once, and the watch
updates them. That saves the battery, and goes on on the always-on screen, where C# may run only once a minute or not at all:

```razor
@* Five minutes that count down, 5:00 until they start, with a bar that empties. *@
<Label Style="TextStyle.LargeNumeral" TimerStart="start" TimerEnd="end">5:00</Label>
<ProgressView Value="1" TimerStart="start" TimerEnd="end" />

@* A stopwatch without an end. *@
<Label Date="startedAt" DateStyle="DateStyle.Timer" />

@code {
    private DateTimeOffset? start;
    private DateTimeOffset? end;

    private void Start()
    {
        start = DateTimeOffset.Now;
        end = start.Value.AddMinutes(5);
    }
}
```

| `DateStyle` | What a `Label` shows of its `Date` |
|---|---|
| `Time`, the default | 18:05, or 6:05 PM where the watch is set to that |
| `Date` | 24 November 2026 |
| `Relative` | How far away it is, before or after, in the two largest units: 2 hr 23 min |
| `Offset` | +2 hours since then, or −2 hours until then |
| `Timer` | 2:23:16 until then, and then up |

- `TimerStart` and `TimerEnd` belong together. The timer counts down to 0:00 and stays there; with `CountsDown="false"` it counts up
  from 0:00 to the whole time. Before the start it waits.
- They take the place of the `Label`'s content and of the `ProgressView`'s `Value`, which show while there is no date.
- The texts are in the watch's language, its digits are equally wide, and both watches word them their own way ("3min 23secs" and
  "3 min, 23 sec").
- On the [always-on screen](#the-always-on-screen) both watches hide the seconds (`4:--`), as they are updated about once a minute there.
- ⚠️ Keep the dates in fields. `TimerEnd="DateTimeOffset.Now.AddMinutes(5)"` in the markup starts again each time the page is drawn.
- ⚠️ The watch goes back to its watch face a while after the wrist was lowered. An app that shows a timer for longer starts a
  [runtime session](src/Watchious.Sdk/README.md#runtime-sessions-and-alarms), which keeps it on the always-on screen.
- ⚠️ Nothing tells the page that a timer has ended. To tap the wrist then, schedule a notification or an alarm session for the
  `TimerEnd`.

The Counter sample's Timer page shows all of it.

### Colors and backgrounds

A page's background works as in MAUI. A page inherits `PageBase` (`@inherits PageBase`, Watchious' counterpart of
MAUI's `ContentPage`, which the template's page already does) and sets `BackgroundColor` or `Background` in its code;
every other page gets the app's default from the theme, the counterpart of MAUI's implicit page style:

```csharp
builder.ConfigureTheme(theme => theme.PageBackgroundColor = Color.FromArgb("#512BD4"));
```

```razor
@page "/splash"
@inherits PageBase

@code {
    protected override void OnInitialized()
    {
        Background = new LinearGradientBrush([new(Color.FromArgb("#512BD4"), 0), new(Colors.Black, 1)], new(0, 0), new(0, 1));
    }
}
```

- The page's `Background` wins over its `BackgroundColor`, and either over the theme's `PageBackground` and
  `PageBackgroundColor`. A page with none of them is black. Unlike MAUI, where a gradient from an implicit style beats
  a page's own `BackgroundColor`, a page's own value always wins here.
- `Color` and the brushes have MAUI's API: `Color.FromArgb("#RRGGBB")` or `#AARRGGBB`, MAUI's named `Colors`,
  `SolidColorBrush`, `LinearGradientBrush` (its points relative to the page) and `RadialGradientBrush` (its radius a
  fraction of the page's longer side).
- A change shows at once: the navigation follows the page's and the theme's `PropertyChanged`, and a page or service
  can inject `WatchiousTheme` and change it while the app runs.
- Underneath, the navigation reads a page through `IPage` and the theme through `ITheme`, so an app can write its own
  page base class, or register its own `ITheme` in the builder's `Services`.
- Only a page the navigation opens counts: a `PageBase` component used inside another page is part of that page.
- ⚠️ **On the [always-on screen](#the-always-on-screen) both watches show every page black**, as Wear OS requires there.

The Counter sample's Background page shows a color, both gradients and the theme's default.

The theme also has the app's colors. The controls show them by themselves, on both watches and in the preview:

```csharp
builder.ConfigureTheme(theme =>
{
    theme.Primary = Color.FromArgb("#FF9F0A");
    theme.UseDynamicColor = true;
});
```

| Theme | Apple Watch | Wear OS |
| --- | --- | --- |
| `Primary`, the accent color | Buttons, switched on toggles, progress and gauges (SwiftUI's `tint`) | The same, as Material's `primary` and the colors derived from it |
| `OnPrimary` | Text on a control with `ThemeColors.Primary` as its background | Text on buttons |
| `Surface` | A `List`'s rows and text fields | Toggles that are off, text fields and the track of a progress view |
| `Error` | Where a page uses it | The same |

- A color that isn't set is the platform's own. The text on `Surface` and `Error` is black or white, whichever can be read, and so
  is `OnPrimary` when it isn't set.
- A page uses the same colors through `ThemeColors`, wherever a control or a page takes a `Color`, also in a gradient:
  `<Button Text="Delete" BackgroundColor="ThemeColors.Error" />`.
- `UseDynamicColor` takes the watch face's colors instead, on Wear OS 6 and newer. Everywhere else, and on a watch that has it turned
  off, the theme's own colors show.
- Both watches are always dark: watchOS has no light mode, and Wear OS wants black behind an app. So there is one set of colors.
  On an Apple Watch the accent color is also the text of a button, on a dark shade of itself, so a light color reads best.

The Counter sample's Theme page changes all of them while the app runs.

A control with a value (`Toggle`, `CheckBox`, `RadioButtonGroup`, `Picker`, `DatePicker`, `TimePicker`, `DurationPicker`, `Slider`, `Stepper`, `DigitalCrownRotation`, `TextField`, `Editor`) shows the value the page passes it. With
`@bind-IsOn`, `@bind-IsChecked`, `@bind-SelectedValue`, `@bind-SelectedIndex`, `@bind-Value` or `@bind-Text` the page takes the user's change; a page that handles the
change itself and doesn't take it, because what it starts failed, keeps the control as it was. While the user types or turns the
crown, the control shows the user's value, and half a second after the last change the page's.

A test (`HostCoverageTests`) fails when a control, attribute, event or enum value of the C# controls appears nowhere
in the SwiftUI host, the Compose host or the browser preview. It reads each host's sources as text, so it catches a
name a host lacks altogether, not one that is read on another control only. An element a host doesn't know, such as a misspelled
tag in the markup, is logged, and in a Debug build it shows a ⚠️ with its name in its place.

`DigitalCrownRotation` is SwiftUI's `digitalCrownRotation` modifier as a wrapper: the crown turns `Value` from
`From` through `Through` in steps of `By` (default 1), clockwise up, and its content shows the value. On Wear OS the
crown or the rotating bezel turns it, one step per detent. On a screen that scrolls, the crown scrolls until the user
touches the content, as with a `Picker`, or [until the page gives it the crown](#which-control-the-crown-turns):

```razor
<DigitalCrownRotation @bind-Value="weight" From="0" Through="200" By="2.5" OnIdle="SaveAsync">
    <Label Style="TextStyle.Title">@weight kg</Label>
</DigitalCrownRotation>
```

- `Sensitivity` says how far the crown turns for one step. The default, `High`, gets far with one turn: about 75 steps on an Apple Watch and
  24 on Wear OS, one for each click. `Medium` is for values that should be easy to hit, such as minutes, with 12 steps a turn, and `Low` for
  a few that are chosen with care, with 4.
- With `IsContinuous` the value goes on at `From` after `Through`, and the other way round, as on a clock. Otherwise it stays there.
- `OnIdle` runs once the crown has come to rest, half a second after it last changed the value: the moment to save it or to ask a server.
- `IsHapticFeedbackEnabled="false"` turns off the click of each step.

`Image` shows a file of `Resources/Images` by its name: `<Image Source="lake" />` for `lake.svg`, `lake.png` or `lake.jpg`. The build
draws an SVG in the pixels of each watch, and makes a photo as small as its `BaseSize`
([Images](src/Watchious.Sdk/README.md#images)):

```razor
<Image Source="lake" Aspect="Aspect.AspectFill" HeightRequest="70" HorizontalOptions="LayoutOptions.Fill" />
<Image Source="mountain" TintColor="ThemeColors.Primary" />
```

It has the size of its picture, or less where there is less room. With a `WidthRequest` or a `HeightRequest`, or with
`HorizontalOptions` `Fill`, the other side follows the picture's proportions. When both are given, `Aspect` says how the picture is drawn
into them, as in MAUI: `AspectFit` shows all of it (the default), `AspectFill` fills them and cuts off what doesn't fit, `Fill`
stretches it, and `Center` shows it in its own size. `TintColor` draws an icon, or a picture's opaque parts, in one color.

`Source` also takes an `https` address, and a picture that the page has as bytes, such as a QR code or a download that needs the
user's sign-in:

```razor
<Image Source="https://example.com/avatar.jpg" Placeholder="person" WidthRequest="40" HeightRequest="40" />
<Image Source="@qrCode" WidthRequest="110" />

@code {
    private string? qrCode;

    protected override void OnInitialized() => qrCode = ImageSource.FromBytes(MakeQrCode());
}
```

- The watch downloads the picture when its row comes onto the screen, and decodes only the pixels that it shows. It keeps the file as
  long as the server's `Cache-Control` says, and shows an old one while it has no connection.
- `Placeholder` names an app image that shows until then, and when the picture can't be loaded, which is in the log. When the app comes
  back to the screen, it tries again. Give the `Image` its width and height, so that the page doesn't move when the picture arrives.
- PNG, JPEG and WebP work on both watches. A watch can't draw an SVG from the web.
- `ImageSource.FromBytes` and `FromStreamAsync` make a text of the bytes, which goes to the screen with the page: make it once and
  not on every render, and use it for small pictures.

`Image` also shows system icons in each platform's own style: `<Image Icon="Icon.Heart" />` is the SF Symbol `heart.fill` on watchOS and the
Material icon `Favorite` (Rounded, the style of Wear OS) on Wear OS. An icon takes the colour of the text around it, and on watchOS its size
too (Wear OS draws it 24 dp); `WidthRequest` or `HeightRequest` sizes it, and one of them sizes both sides, as icons are square.
`AppleSymbol` and `MaterialIcon` name any other icon of one platform, and win over `Icon` there: `<Image Icon="Icon.Walk"
AppleSymbol="figure.hiking" MaterialIcon="Hiking" />`. When that name isn't found, `Icon` stands in. A name a platform doesn't have is
logged, and a debug build shows a ⚠️ with the name in its place. The build warns about a `MaterialIcon` that doesn't exist
([`WATCHIOUS039`](docs/troubleshooting.md#watchious039)). The preview draws the icons, and any `MaterialIcon`, with the font that comes with
it, Google's Material Icons Round. Apple allows its symbols only on its own platforms, so an `AppleSymbol` is the control's `MaterialIcon` or
`Icon` there, with the symbol's name under the mouse, and only its name when the control has neither.

<details>
<summary>The shared icons</summary>

| `Icon` | SF Symbol | Material icon (Rounded) |
|---|---|---|
| `Heart` | `heart.fill` | `Favorite` |
| `Star` | `star.fill` | `Star` |
| `Bell` | `bell.fill` | `Notifications` |
| `Home` | `house.fill` | `Home` |
| `Person` | `person.fill` | `Person` |
| `Settings` | `gearshape.fill` | `Settings` |
| `Info` | `info.circle.fill` | `Info` |
| `Warning` | `exclamationmark.triangle.fill` | `Warning` |
| `Search` | `magnifyingglass` | `Search` |
| `Lock` | `lock.fill` | `Lock` |
| `Plus` | `plus` | `Add` |
| `Minus` | `minus` | `Remove` |
| `Checkmark` | `checkmark` | `Check` |
| `Close` | `xmark` | `Close` |
| `Edit` | `pencil` | `Edit` |
| `Delete` | `trash.fill` | `Delete` |
| `Refresh` | `arrow.clockwise` | `Refresh` |
| `Share` | `square.and.arrow.up` | `Share` |
| `ChevronLeft` | `chevron.left` | `ChevronLeft` |
| `ChevronRight` | `chevron.right` | `ChevronRight` |
| `ChevronUp` | `chevron.up` | `KeyboardArrowUp` |
| `ChevronDown` | `chevron.down` | `KeyboardArrowDown` |
| `ChevronBackward` | `chevron.backward` | `KeyboardArrowLeft` |
| `ChevronForward` | `chevron.forward` | `KeyboardArrowRight` |
| `Play` | `play.fill` | `PlayArrow` |
| `Pause` | `pause.fill` | `Pause` |
| `Stop` | `stop.fill` | `Stop` |
| `Microphone` | `mic.fill` | `Mic` |
| `Speaker` | `speaker.wave.2.fill` | `AutoMirrored.VolumeUp` |
| `Music` | `music.note` | `MusicNote` |
| `Phone` | `phone.fill` | `Phone` |
| `Message` | `message.fill` | `AutoMirrored.Chat` |
| `Location` | `mappin.and.ellipse` | `LocationOn` |
| `Calendar` | `calendar` | `CalendarToday` |
| `Clock` | `clock.fill` | `Schedule` |
| `Timer` | `timer` | `Timer` |
| `Alarm` | `alarm.fill` | `Alarm` |
| `Run` | `figure.run` | `AutoMirrored.DirectionsRun` |
| `Walk` | `figure.walk` | `AutoMirrored.DirectionsWalk` |
| `Bike` | `figure.outdoor.cycle` | `AutoMirrored.DirectionsBike` |
| `Swim` | `figure.pool.swim` | `Pool` |
| `Dumbbell` | `dumbbell.fill` | `FitnessCenter` |
| `Flame` | `flame.fill` | `LocalFireDepartment` |
| `Bolt` | `bolt.fill` | `Bolt` |
| `Drop` | `drop.fill` | `WaterDrop` |
| `Moon` | `moon.fill` | `Bedtime` |
| `Sun` | `sun.max.fill` | `WbSunny` |
| `Battery` | `battery.100` | `BatteryFull` |
| `Wifi` | `wifi` | `Wifi` |
| `List` | `list.bullet` | `AutoMirrored.List` |

</details>

⚠️ **A `MaterialIcon` that isn't written out in a `.razor` or `.cs` file needs an item in the app's project**:
`<WatchiousMaterialIcon Include="Hiking" />`. Release builds run R8 (`AndroidLinkTool=r8`, which the Watchious SDK turns
on), and R8 keeps only the icons it is told about, while a `MaterialIcon` is found by its name at run time. The build reads
the names in the `.razor` and `.cs` files of the app and of the projects it references. It warns about an expression, such as
`MaterialIcon="@icon"` ([`WATCHIOUS016`](docs/troubleshooting.md#watchious016)), but not about a page from a NuGet package. Without the item such an icon works in a debug build and is gone in a release build.

Wear OS's own controls are in the namespace `Wear`, so the markup says which platform they are for. They sit on the edges of the
round screen while their page is shown, wherever the page puts them. An Apple Watch shows nothing in their place, also no row in a
`List`:

- `Wear.TimeText`: every Watchious screen on Wear OS shows the clock along its top edge; `Text` goes before the time on
  this page, as in "Run · 10:09".
- `Wear.CurvedText`: text along the bottom edge. It shares the bottom with the page's main action, so a page has one or the
  other.

What only an Apple Watch has is in the namespace `Apple`, and a Wear OS watch shows nothing in its place: `Apple.NowPlayingView`, the watch's
own [media controls](#music-and-podcasts) on a page of the app.

Styling uses semantic tokens (`TextStyle.Title`, `ThemeColors.Primary`) plus a few explicit values such as colour, padding and
font size. There is no CSS.

### Buttons

```razor
<Button Text="Start run" SecondaryText="5 km" Icon="Icon.Play" OnClick="StartAsync" />
<Button Text="Delete" Style="ButtonStyle.Tonal" Role="ButtonRole.Destructive" OnClick="DeleteAsync" />
<Button Text="Undo" Size="ButtonSize.Compact" OnClick="Undo" />
<IconButton Icon="Icon.Plus" Description="Add a set" OnClick="AddSet" />
```

| `Style` | watchOS | Wear OS |
|---|---|---|
| `Automatic` (the default) | SwiftUI's gray button, or the row itself in a `List` | `Filled`, an `IconButton` `Tonal`, a `Button` with `ButtonRole.Cancel` `Outlined` |
| `Filled`: the page's main action | `.borderedProminent`: the theme's `Primary`, or a lighter gray | `Button` |
| `Tonal` | `.bordered` | `FilledTonalButton` |
| `Outlined` | `.bordered`, as watchOS has no outlined buttons | `OutlinedButton` |
| `Plain`: only its text | `.plain` | `ChildButton` |

- `Role="ButtonRole.Destructive"` gives every style the theme's `Error` color. `TextColor` and `Background` win over the colors of
  the style and the role.
- `Icon` is before the text, with `AppleSymbol` and `MaterialIcon` for one platform's own, as in `Image`. `SecondaryText` is a smaller
  text below the `Text`.
- `Size="ButtonSize.Compact"` is a lower button with one line of text, without the `SecondaryText`. On Wear OS it is only as wide as
  its content, unless it has `LayoutOptions.Fill`.
- An `IconButton` is round. A `WidthRequest` or a `HeightRequest` alone sets both its sides, and its icon grows with them.
- In a `List` on an Apple Watch a `Button` is the row. A compact one, an `IconButton`, and buttons in a stack keep their own shape.

The Counter sample's Buttons page shows them.

### Cards

A `Card` shows what belongs together, such as one run of a list. With an `OnClick` the whole card is a button:

```razor
<List>
    @foreach (var run in runs)
    {
        <Card Title="@run.Name" Time="@run.Time" Icon="Icon.Run" OnClick="() => Navigation.GoToAsync(Routes.Run(run.Id))">
            <Label>@run.Distance</Label>
        </Card>
    }
    <Card Title="This week" Subtitle="3 runs" Style="CardStyle.Outlined" />
    <Card Title="Lake" BackgroundImageSource="lake" />
</List>
```

- All of its texts are optional. Each platform puts them where its own cards have them: the `Subtitle` is under the `Title` on an Apple Watch
  and under the content on Wear OS. The `Time` is beside the `Title`, or above it when there is no room, and on Wear OS also when the card has
  no content.
- `Icon` is before the `Title`, with `AppleSymbol` and `MaterialIcon` for one platform's own, as in `Image`.
- `Style="CardStyle.Outlined"` is a line around the card instead of the filled background.
- `BackgroundImageSource` takes what an `Image`'s `Source` takes. The picture fills the card, and is darkened so that the texts can be read. The
  card's `Background` shows until a picture from the web is loaded.
- A card is as wide as there is space, unless it has a `WidthRequest`, and cards in an `HStack` share the width. What is in it starts at its
  left side, unless it has `HorizontalOptions`.
- A `Button` in a card keeps its own `OnClick`.
- VoiceOver and TalkBack read a card's texts together.

The Counter sample's Cards page shows them.

### Check boxes and radio buttons

A `CheckBox` is a row that the user checks, and a `RadioButtonGroup` has rows of which the user chooses one:

```razor
<List>
    <Section Header="Repeat">
        <CheckBox Text="Saturday" @bind-IsChecked="isOnSaturday" />
        <CheckBox Text="Sunday" @bind-IsChecked="isOnSunday" />
    </Section>
    <Section Header="Units">
        <RadioButtonGroup @bind-SelectedValue="units">
            <RadioButton Value="Units.Kilometers" Text="Kilometers" />
            <RadioButton Value="Units.Miles" Text="Miles" />
        </RadioButtonGroup>
    </Section>
</List>
```

On Wear OS they have Material's box and circle. An Apple Watch has neither: there a checked row has a checkmark, as in the
system's own lists.

- A `Toggle` is for a setting that takes effect at once, check boxes are for picking some of several things, and radio buttons
  for one of a few. For more than about five options a `Picker` takes less room.
- The `Value` of each `RadioButton` has the type of the group's `SelectedValue`, such as an `enum` or a `string`
  (`Value="@("km")"`). A group isn't a control of its own: its buttons are rows of the `List` or controls of the stack that it
  is in, and may be in several `Section`s.
- With an `OnClick` the row has two parts. A tap on the text opens the alarm, for example, and one on the box turns it on:
  `<CheckBox Text="7:00" @bind-IsChecked="alarm.IsOn" OnClick="OpenAlarm" />`.
- When the page doesn't take the user's choice, the row stays as it was.

The Counter sample's Alarms page (under Device) has check boxes, and Settings > Units radio buttons.

### Pickers

A `Picker` is for one of many options. In a `List` it is a row with the chosen one, which opens a screen with all of them, and anywhere
else a wheel that the finger or the crown turns:

```razor
<List>
    <Picker Text="Activity" Items="activities" @bind-SelectedIndex="selectedActivity" />
</List>
```

- `Style` picks one of the two itself: `PickerStyle.Wheel` or `PickerStyle.NavigationLink`. ⚠️ A wheel in a `List` takes the swipes that
  would scroll that.
- To show all options on the page itself, use [radio buttons](#check-boxes-and-radio-buttons): a `RadioButtonGroup` with a `@foreach`.
- The page hears of a new option once the wheel stands still, not of each one on the way.

A `PickerGroup` puts several wheels beside each other, such as the reps and the weight of a set, or the hours and minutes of a pause. What
is between them can be a text:

```razor
<PickerGroup>
    <Picker Text="Reps" Items="reps" @bind-SelectedIndex="selectedReps" />
    <Label>×</Label>
    <Picker Text="kg" Items="weights" @bind-SelectedIndex="selectedWeight" />
</PickerGroup>
```

- The wheels share the width equally. Two or three fit on a watch.
- The crown turns the wheel that was touched last. On Wear OS the others only show their chosen option meanwhile, as with
  Material's own pickers.

The Counter sample's Set page (under Device) has two wheels, and its Controls page a row.

### Dates, times and durations

A `DatePicker`, `TimePicker` or `DurationPicker` is a row with what is chosen, which opens a screen of its own to choose something else:

```razor
<List>
    <TimePicker Text="Wake up" @bind-Time="wakeUp" />
    <DatePicker Text="Race day" MinimumDate="today" @bind-Date="raceDay" />
    <DurationPicker Text="Pause" Units="DurationUnits.MinutesSeconds" @bind-Duration="pause" />
</List>
```

- They are bound to a `TimeOnly`, a `DateOnly` and a `TimeSpan`, so no time zone moves them.
- The row and the screen write them as the user reads them: in the app's language, and with the 12 or 24 hours that are set on the watch.
- A `DatePicker` goes from `MinimumDate` to `MaximumDate`, by default from 1900 to 2100.
- A `TimePicker` with `ShowsSeconds` has the seconds too. Without it, a newly chosen time has none.
- A `DurationPicker` is for a timer or a pause. Its `Units` are the hours, minutes and seconds by default, `DurationUnits.HoursMinutes` or
  `DurationUnits.MinutesSeconds`. It is always shorter than a day, and with `MinutesSeconds` than an hour.
- The page hears of it once the user confirms the screen. A swipe back on Wear OS and the ✕ on the Apple Watch change nothing.

The alarms of the Counter sample (Device > Alarms) have one of each.

### Sliders and steppers

A volume, a number of reps or a weight is set by touch, by the crown or by the screen reader:

```razor
<Slider @bind-Value="volume" Maximum="10" Step="1" Description="Volume" />
<Stepper @bind-Value="reps" Minimum="1" Maximum="30" Description="Reps" />
<Stepper @bind-Value="weight" Maximum="200" Increment="2.5" Description="Weight">
    <Label>@($"{weight} kg")</Label>
</Stepper>
```

- A `Slider` goes from `Minimum` (0) to `Maximum` (1), and one tap or one step of the crown changes its `Value` by `Step`, a tenth of the
  range by default. With few steps the bar has a part for each of them.
- A `Stepper` goes from 0 to 100 and changes by an `Increment` of 1. It shows the number in the watch's language, or its content.
- The last step may be a smaller one: with an `Increment` of 3 and a `Maximum` of 10, 9 goes to 10, and back to 9.
- The crown turns the one that was touched last, and on a page that doesn't scroll the first one from the start
  ([more](#which-control-the-crown-turns)). While it turns, Wear OS shows the level on the screen's edge.
- A `Stepper` that is all a page has is Material's own on Wear OS. It fills the screen, also where the time is. A `Wear.TimeText`, a
  `ToolbarItem`, a `Margin` or a size makes it a row again, as it is between other controls.
- Both are as wide as there is space, unless they have a `WidthRequest`.
- In the preview the mouse wheel and the arrow keys stand in for the crown.

The Counter sample's Sliders page shows them.

### Which control the crown turns

On a page that scrolls, the crown scrolls it until the user touches a `DigitalCrownRotation`, `Slider`, `Stepper` or `Picker`. With
`IsFocused` a control has the crown as the page opens, such as the minutes of a timer above its "Start" button:

```razor
<List>
    <DigitalCrownRotation IsFocused="true" @bind-Value="minutes" From="1" Through="60" IsContinuous="true"
                          Sensitivity="CrownSensitivity.Medium" Description="Minutes">
        <Label Style="TextStyle.LargeNumeral">@(minutes):00</Label>
    </DigitalCrownRotation>
    <Button Text="Start" OnClick="Start" />
</List>
```

- The user can always take the crown elsewhere: a touch on another control gives it to that one, and a finger that scrolls the page to the
  page. On Wear OS a touch beside the controls does that already.
- `@bind-IsFocused` tells the page about it, for example to frame the chosen value, and moves the crown when the page changes it: after the
  hours are set, to the minutes, and with `false` back to the page. Only one control has it. Without `@bind-` only a change of `IsFocused`
  moves it, not each new render.
- Where nothing scrolls and no control has `IsFocused`, the first one has the crown.
- ⚠️ Give it to a control that is on the screen as the page opens. One further down a `List` isn't drawn yet, and would take the crown once the
  user scrolls to it.
- A text field has no `IsFocused`: writing in one opens the watch's keyboard, which is up to the user.

The Counter sample's Timer page sets its minutes this way, and a button of its Intervals page moves the crown from wheel to wheel.

### Text input

`TextField` takes a line of text and `Editor` a longer one, such as a note, which grows with its text:

```razor
<TextField Placeholder="Distance in km" @bind-Text="distance" Keyboard="Keyboard.Numeric" Completed="SaveAsync" />
<TextField Placeholder="PIN" @bind-Text="pin" Keyboard="Keyboard.Numeric" IsPassword="true" MaxLength="4" />
<TextField Placeholder="Reply" @bind-Text="reply" UseSystemInput="true" Completed="SendAsync" />
<Editor Placeholder="Note" @bind-Text="note" />
```

- `Completed` runs when the user is done: with "Done" on an Apple Watch and with the keyboard's ✓ on Wear OS. The bound text is the new
  one by then. Leaving the keyboard in another way doesn't run it.
- `Keyboard` tells the watch what the text is: `Default`, `Plain` (no corrections, no capital letters), `Numeric`, `Telephone`, `Email`
  or `Url`.
- ⚠️ **An Apple Watch shows its letters first for each of them.** Apple's documentation promises a number pad for phone numbers, but
  watchOS 27.2 has none in the simulator. A `Picker`, `Stepper`, `Slider` or `DigitalCrownRotation` is the better way to a number on both
  watches.
- On Wear OS `UseSystemInput` opens the system's full-screen input instead of the keyboard: the user picks between voice, keyboard and
  emoji. It suits a reply, because it always starts empty, and what the user writes replaces the text. On a watch without it the
  keyboard opens. An Apple Watch has the same choice for every field, and starts with its text. For a button that
  listens, there is [`ISpeechToText`](#speech).
- `MaxLength` cuts off what the user writes beyond it, never in the middle of an emoji. `IsReadOnly` shows the text as usual and
  doesn't open the keyboard, while `IsEnabled="false"` dims the field too.
- The Apple Watch's keyboard and Google's on Wear OS have no key for a new line, and show the ones in an `Editor`'s text as spaces. They
  stay in the text.
- ⚠️ **Don't let the user type the password of an account on Wear OS.** [Google's quality guidelines](docs/wear-os-quality.md) forbid it; the
  user signs in on the phone.
- In the preview Enter is "Done", and in an `Editor` Ctrl+Enter.

The Counter sample's Text input page has one of each.

### Taps, long presses and swipes

Every control in the layout can listen to them, such as a stack or an `Image`:

```razor
<HStack OnTapped="OpenRunAsync" OnLongPressed="AskToDeleteAsync" OnSwiped="Move">
    <Label>5 km</Label>
    <Label Style="TextStyle.Caption">Today</Label>
</HStack>
<Image Icon="Icon.Heart" OnTapped="Like" NumberOfTapsRequired="2" Description="Like" />

@code {
    private void Move(SwipeDirection direction) => position += direction == SwipeDirection.Left ? -1 : 1;
}
```

- A control that takes taps itself keeps them: a `Button` in the stack has its own `OnClick`. A long press or a swipe that starts on it goes
  to `OnLongPressed` and `OnSwiped`, and the `Button` isn't clicked. A `Button` can have an `OnLongPressed` too.
- Of controls in each other that listen to the same gesture, the innermost one gets it.
- `OnSwiped` comes once, when the finger lifts, with `Right`, `Left`, `Up` or `Down`. What the page does with a swipe goes first: up and
  down scroll a `List` and a `ScrollView`, left and right a horizontal `ScrollView`, and a `TabView` turns its tabs.
- Wear OS goes back on every swipe to the right, or closes the app on its first page. A page with `IsBackEnabled = false` gets that swipe. An
  Apple Watch goes back only from the screen's left edge.
- VoiceOver and TalkBack say that a control with `OnTapped` is a button. Not everybody can swipe or hold, so offer the same in another way.
- In the preview, click, hold or drag with the mouse.

The Counter sample's Gestures page shows them.

### Screen sizes

An Apple Watch is 162 to 211 points wide, and a Wear OS watch has 192 dp or more, usually round. A page doesn't have to do much
about it:

- The margins around a page's content are the platform's own on every size: SwiftUI's on watchOS, Material's on Wear OS.
- **Round screens** have less width near the top and bottom. A `List` and a `ScrollView` start and end farther from the edge
  when a wide control such as a `Button` is there. On top of that, each control in a page or `ScrollView` that stands near the top
  or bottom, and the first and last row of a `List`, gets only the width that the screen has there: a button gets narrower, and
  a long text takes more lines.
- **The rows of a `List` on Wear OS** get smaller and fainter near the top and bottom of the screen, as in the watch's own apps. They keep
  their size when the user has reduced motion, and in a `ScrollView`. watchOS does it its own way.
- **Text that doesn't fit** gets smaller instead of breaking a word into two or, on Wear OS, losing its last line, as can happen on a small
  watch with the largest text of the watch's settings. It never gets smaller than 12 points or dp; what is too long even then, such as a web
  address, keeps its size. A control with `MaxLines` or a `LineBreakMode` still cuts its text off as you say, and a `LabeledContent` puts its
  value below the label when a word of one of them doesn't fit beside the other.
- **A page without a `List` or `ScrollView`** that needs more height than the screen has scrolls, until it fits again. An `Image` or
  `NativeView` without a `HeightRequest` gets smaller first.
- `IDeviceDisplay.MainDisplayInfo` tells the size, for a page that shows less on a small watch. As in MAUI, `Width` and `Height`
  are in pixels, and `Density` is the pixels of a dp or point. `ScreenSize` is `Small` or `Large`: large is 225 dp and more on
  Wear OS ([Google's breakpoint](https://developer.android.com/training/wearables/compose/screen-size)), and 45 mm and more on
  watchOS.

```razor
@inject IDeviceDisplay DeviceDisplay

<Label Style="TextStyle.LargeNumeral">@pace</Label>
@if (DeviceDisplay.MainDisplayInfo.ScreenSize == ScreenSize.Large)
{
    <Label Style="TextStyle.Caption">@averagePace on average</Label>
}
```

The [preview](#preview-inspector-and-live-mode) has a list of watches to try a page on, from the smallest to the largest, and one of the
text sizes in a watch's settings. Its "All watches" shows the page on small, large and square watches side by side, with normal and with the
largest text. The Counter sample's Screen page shows all of `IDeviceDisplay`.

### The always-on screen

When the user lowers the wrist, the watch dims the screen, and the app stays on it. Everyone nearby can read it then, and the watch
redraws it only now and then. The controls follow by themselves:

| | On the dimmed screen |
|---|---|
| Wear OS | Mostly black, as [Google asks](https://developer.android.com/training/wearables/always-on): buttons, cards and switches are outlines instead of filled shapes, rings and bars are thin lines, and pictures are darker |
| Apple Watch | watchOS darkens the whole screen; the controls look as before |
| Both | Pages are black, a spinner stands still, and timers hide their seconds |

A page says what else has to change:

```razor
<Label Style="TextStyle.LargeNumeral" AmbientText="--">@heartRate</Label>
<Label IsPrivate="true">@patientName</Label>
@if (!IsAmbient)
{
    <Button Text="Stop" OnClick="Stop" />
}

@code {
    [CascadingParameter(Name = "IsAmbient")]
    public bool IsAmbient { get; set; }
}
```

- A `Label`'s `AmbientText` is shown instead of its text, for a value that would be old by the time the user looks.
- `IsPrivate` puts a dark block in the place of a control, for a name, a message or a health value. On a stack it covers all that is in it.
- The watch shows both by itself, without C#. `IsAmbient` draws the page again when the screen dims and when it lights up. Leave a
  control where it is if you can, so that the page doesn't jump.
- `IAmbientMode.AmbientTick` comes about once a minute while the screen is dimmed, for a page that shows new values there:

```razor
@implements IDisposable
@inject IAmbientMode AmbientMode

@code {
    protected override void OnInitialized() => AmbientMode.AmbientTick += OnAmbientTick;

    public void Dispose() => AmbientMode.AmbientTick -= OnAmbientTick;

    private void OnAmbientTick(object? sender, EventArgs args) => _ = InvokeAsync(StateHasChanged);
}
```

- ⚠️ **To stay on the dimmed screen, an app needs a workout or a
  [runtime session](src/Watchious.Sdk/README.md#runtime-sessions-and-alarms).** Without one, an Apple Watch pauses the app when it dims the
  screen, so no `AmbientTick` comes, and both watches soon go back to the watch face.
- ⚠️ Wear OS 5 and older show an app on the dimmed screen only once it uses `IAmbientMode` or the `IsAmbient` parameter. Wear OS 6 and
  newer, and an Apple Watch, show every app.
- To see it, turn on "Always-on screen" beside the watch in the [preview](#preview-inspector-and-live-mode), press the power button of a Wear OS
  emulator (`adb shell input keyevent 223`, and `224` to wake it), or start the app in the watchOS simulator, which never dims, with
  `--watchious-ambient` (`dotnet run -f net10.0-watchos -- --watchious-ambient`).

The Counter sample's Dimmed screen page shows all of it.

### Animations

C# says how a change should look, and the watch draws every step of it by itself:

```razor
<ProgressView Value="@done" Animation="Animation.EaseInOut(0.8)" />
<Label ContentTransition="ContentTransition.NumericText">@laps</Label>
@if (isRecord)
{
    <Label Transition="Transition.Opacity | Transition.Scale">New record!</Label>
}
```

| | What moves |
|---|---|
| `Animation` | A control's `Opacity`, `Scale`, `Rotation`, `TranslationX` and `TranslationY`, `Background` and `TextColor`, an `Image`'s `TintColor`, and the value of a `ProgressView` or `Gauge`. Anything else, such as another text or size, is there at once |
| `Transition` | The control when it comes or goes, with `@if`, in a loop or by `IsVisible`: it fades (`Opacity`), grows (`Scale`) or slides in from the left and out to the right (`Slide`), alone or together. The ones beside it make room |
| `ContentTransition` | The digits of a `Label` that change: they roll up to a larger number and down to a smaller one. `NumericText` works for a timer, too |
| `BackgroundAnimation` | A page's own background, set in C# like its `Background` |
| `RepeatingAnimation` | The control, until the parameter is `null`: `Pulse` makes it larger or smaller and back, `Fade` lets it fade and come back, and `Spin` turns it |
| `ScaleToAsync`, `RotateToAsync`, `TranslateToAsync`, `FadeToAsync` | The control, [once and when C# says so](#motions-from-c) |

- `Animation.Linear`, `EaseIn`, `EaseOut` and `EaseInOut` take their seconds, and `Spring` also a bounce. A `Transition` and
  `ContentTransition` use the control's `Animation`, or `Animation.Default`, a spring of half a second.
- A glow that breathes needs one change for each breath, instead of one for each step:

```razor
@inherits PageBase

@code {
    private void BreatheIn()
    {
        BackgroundAnimation = Animation.EaseInOut(4);
        Background = new RadialGradientBrush([new GradientStop(Colors.Teal, 0), new GradientStop(Colors.Black, 1)], new Point(0.5, 0.5), 0.75);
    }
}
```

- Give a control in a loop a `@key`. Without one, Blazor changes the texts of the rows and removes the last one, so that is the row that
  leaves.
- A `List`, `ScrollView` or `TabView` with a `Transition` comes in place of a page's spinner with it.
- A row of a `List` that has a `Transition` always fades, in the platform's own way. Digits roll at SwiftUI's own speed on an Apple Watch.
- A gradient moves into another one of the same kind with as many stops. Other backgrounds fade into each other.
- A heart that beats with the user's needs no render for each beat. A new pace starts with the next half of a beat on an Apple Watch,
  and at once on Wear OS:

```razor
<Image Icon="Icon.Heart" RepeatingAnimation="RepeatingAnimation.Pulse(seconds: 60.0 / heartRate)" />
```

- With the watch's setting for less motion (Reduce Motion on an Apple Watch, Remove animations on Wear OS), and on the
  [dimmed screen](#the-always-on-screen), everything changes at once, and nothing repeats. `IAccessibilitySettings` tells the page, for what it moves itself:

```razor
@inject IAccessibilitySettings Accessibility

@if (!Accessibility.IsReduceMotionEnabled)
{
    <Confetti />
}
```

It also knows `IsReduceTransparencyEnabled` (Apple Watch only), `IsHighContrastEnabled` (on Wear OS since version 6) and
`IsScreenReaderEnabled`, and raises `SettingsChanged`. The [preview](#preview-inspector-and-live-mode) has a switch for each under
"Accessibility". The Counter sample's Animations page shows all of it.

#### Motions from C#

For what happens once, such as a shake after a wrong answer, every control has MAUI's `ScaleToAsync`, `RotateToAsync`,
`TranslateToAsync` and `FadeToAsync`. Get the control with `@ref`:

```razor
<Button @ref="answer" Text="42" OnClick="CheckAsync" />

@code {
    private Button answer = null!;

    private async Task CheckAsync()
    {
        foreach (var x in new[] { 12, -9, 6, -3, 0 })
        {
            await answer.TranslateToAsync(x, 0, 60);
        }
    }
}
```

- They take their length in milliseconds and move as fast at the end as at the start, as in MAUI, or an `Animation` such as
  `Animation.Spring(0.4, bounce: 0.5)` in place of the length.
- The task ends when the control is there. As in MAUI it is `true` when something else came first: another motion of the same kind, or a
  new value from the page. When the control is gone, such as with its page, the task is canceled, and the method that waits for it ends
  there without an error.
- The control stays as the motion left it until the page gives the parameter another value.
- Motions of several kinds run side by side: `await Task.WhenAll(icon.ScaleToAsync(1.3), icon.RotateToAsync(90))`.
- With less motion and on the dimmed screen the control is there at once, and the task still takes its time. So leave a motion that is only
  decoration out when `IsReduceMotionEnabled` is `true`, and use a `RepeatingAnimation` for one that repeats: that rests by itself.

#### What an animation costs the battery

Every frame costs, whoever computes it. One label that fades in and out, in a Release build on the Wear OS 5 emulator, in processor time
per second:

| | The app's own threads | Drawing | Frames |
|---|---:|---:|---|
| Nothing moves | 0 ms | 0 ms | None |
| `Animation="Animation.EaseInOut(4)"`, a change every four seconds | 22 ms | 108 ms | As many as the display shows |
| A `PeriodicTimer` that changes `Opacity` 60 times a second | 81 ms | 100 ms | As many as the display shows |
| The same, 30 times a second | 51 ms | 75 ms | 30 a second |
| The same, ten times a second | 19 ms | 22 ms | 10 a second, which looks jerky |

The emulator doesn't draw like a watch, so the second column only shows that frames cost. The first one is the app's own work, which a
watch's slower processor takes longer for.

- Let the watch do the steps (`Animation`, `Transition`, `ContentTransition`). It is as smooth as it gets, for a quarter of the app's
  own work.
- Let nothing move without end. A page that stands still costs nothing, while the calmest endless animation keeps the processor and the
  display busy. Play it a few times, or only while something really happens. A `RepeatingAnimation` costs as much as an `Animation` that
  never stops, so set it to `null` when the recording or the workout is over.
- For a value that changes, send it as often as someone can read it: a heart rate once a second, not with each reading.
- A clock or a countdown needs neither: [the watch updates it](#times-and-timers), also on the dimmed screen.

### Accessibility

VoiceOver and TalkBack read a control's `Text`, whether it is on or off, how far a progress view or gauge is, and a page's title and a
section's header as headings. A page adds what they can't know, and every control has the parameters for it:

```razor
<HStack Description="@($"Heart rate: {bpm} beats per minute")">
    <Image Icon="Icon.Heart" />
    <Label Style="TextStyle.LargeNumeral">@bpm</Label>
</HStack>
<IconButton Icon="Icon.Plus" Description="Add a set" Hint="Says how many there are" AutomationId="add-set" OnClick="AddSet" />
<Toggle Description="Sound" @bind-IsOn="hasSound" />
```

| Parameter | |
| --- | --- |
| `Description` | What is said instead of the control's text. On a stack it stands for all that is in it; when something in it can be used, such as a button, it names the group |
| `Hint` | What using the control does. VoiceOver says it after a pause, and the user can turn that off. ⚠️ TalkBack says it right after the name, as Compose has no place for it, so keep it short |
| `IsHeading` | Screen readers jump from heading to heading. A `Label` with `TextStyle.Title` or `TextStyle.LargeTitle` is one, unless it is `false` |
| `IsAccessibilityHidden` | Skips the control and all that is in it: a decoration, or something that is said elsewhere |
| `AutomationId` | What UI tests find the control by, and nobody hears: `accessibilityIdentifier` for XCUITest, the resource id for UI Automator, `data-automation-id` in the preview |

- **Every control needs a name.** A `Toggle`, `CheckBox` or `RadioButton` with neither a `Text` nor a `Description` gets the build warning
  [WATCHIOUS028](docs/troubleshooting.md#watchious028), and so does a `Slider` or `Stepper` without a `Description`. A `ToolbarItem` that shows an `Icon` says its `Text`.
  An `IconButton`, and a `Button` with only an icon, say the icon's own name, which Wear OS has only in English: give them a
  `Description`.
- `DigitalCrownRotation` is a slider for both screen readers, so it can be turned without the crown. A `Description` says what is turned.
- `ISemanticScreenReader.Announce("4 sets")` says a change that happened elsewhere on the page. It says nothing while the screen
  reader is off.
- Texts grow with the text size in the watch's settings, and with them the rings of `ProgressView` and `Gauge` and the wheel of a `Picker`. A
  `WidthRequest` or `HeightRequest` doesn't, so leave a text its own size. A page that gets too high scrolls ([Screen sizes](#screen-sizes)).
  On an Apple Watch texts are also bold when the user has switched Bold Text on.

The Counter sample's Accessibility page shows all of it.

### Lists with sections

A settings page is a `List` of `Section`s with labeled rows and rows that open a page:

```razor
<List>
    <Section Header="Workout" Footer="Used from the next workout on.">
        <LabeledContent Text="Distance" Value="5.2 km" />
        <NavigationLink Text="Units" Value="Kilometres" Route="@Routes.Units()" />
        <Toggle Text="Sound" @bind-IsOn="hasSound" />
    </Section>
    <Section IsEnabled="hasSound">
        <HeaderContent>
            <Image Icon="Icon.Speaker" WidthRequest="16" HeightRequest="16" />
            <Label>Sound</Label>
        </HeaderContent>
        <ChildContent>
            <NavigationLink Text="Volume" Route="@Routes.Volume()" />
        </ChildContent>
    </Section>
</List>
```

- `HeaderContent` and `FooterContent` take controls instead of a text and put them side by side. A `Label` without a `Style`
  looks like the header or footer it is in.
- `LabeledContent` takes controls instead of its `Value` too. When its text and value are both long, they share the row's width.
- `NavigationLink` calls `INavigation.GoToAsync` with its `Route`, and its `Parameters` if it has any. It is styled like a `Button`, with `TextColor`, `FontSize` and
  the others.
- `IsVisible` and `IsEnabled` of a section count for all of its rows, and `IsVisible` for its header and footer too. A section
  has no other properties of a view.
- ⚠️ Don't put a section into another one: a watch has no room for two levels of headers.

The Counter sample's Settings page has all of them.

### The rows of a list

`Style` says how the rows of a `List` look while they scroll:

```razor
<List Style="ListStyle.Carousel">
    @foreach (var run in runs)
    {
        <Card Title="@run.Name" Subtitle="@run.Distance" Time="@run.Day" Icon="Icon.Run" />
    }
</List>
```

| `ListStyle` | What it does |
|---|---|
| `Automatic` | `Elliptical` on Wear OS, and SwiftUI's own choice on an Apple Watch |
| `Plain` | The rows keep their size, wherever they are on the screen |
| `Elliptical` | The rows get smaller towards the top and bottom of the screen |
| `Carousel` | Like `Elliptical`, and a row comes to rest in the middle after each swipe or turn of the crown. For a few large rows, each of which the user looks at |

- On Wear OS the rows also fade and move closer to each other near the edges, as in the watch's own apps. They stay as they are when the user has
  turned the watch's motions off.
- An Apple Watch draws a platter behind each row. The `Background` of the control in the row fills it, with its round corners, and a `BackgroundColor` of
  `Colors.Transparent` takes it away. A control with a `WidthRequest`, or with `HorizontalOptions` other than `Fill`, keeps its background to itself.
- Wear OS has no platters: a row looks like the control in it. For a background with round corners on both watches, use a `Card`.

### Actions beside a row

A swipe to the side shows what the user can do with a row, such as deleting it. Put the row in a `SwipeView`:

```razor
<List>
    @foreach (var item in items)
    {
        <SwipeView @key="item">
            <RightItems>
                <SwipeItem Text="Delete" IsDestructive="true" OnInvoked="() => items.Remove(item)" />
            </RightItems>
            <LeftItems>
                <SwipeItem Text="Bought" Icon="Icon.Checkmark" BackgroundColor="Colors.DarkGreen" OnInvoked="() => item.IsBought = true" />
            </LeftItems>
            <ChildContent>
                <Card Title="@item.Name" Subtitle="@item.Amount" />
            </ChildContent>
        </SwipeView>
    }
</List>
```

The names are MAUI's. A short swipe shows the actions and a tap runs one. On Wear OS a swipe across the whole row runs the first
one at once; an Apple Watch only shows them then too.

- ⚠️ On Wear OS a swipe to the right goes back, so there the `LeftItems` come after the `RightItems`, all at the right side of
  the row. It has room for two actions: a third one isn't shown, and the log says so. Put the most important one first, into
  the `RightItems`.
- After an action the row comes back, unless the page has removed it. Then the rows below move up. Give each `SwipeView` a
  `@key`, so that the right row goes.
- A swipe is easily done by mistake. Before something that can't be brought back, ask with an [alert](#dialogs).
- A `SwipeItem` shows its icon, and screen readers say its `Text`. A destructive one has a trash can and the theme's `Error`
  color without being told.
- VoiceOver and TalkBack offer the actions in their own menus. Nobody else can see that a row has some, so have another way to
  them too, such as a page for the row.
- It works for the rows of a `List`, also in a `Section` or a `Virtualize`. Elsewhere the control is there without the actions,
  as it is while the row is a placeholder or its `Section` is disabled.
- In the preview the mouse pulls the row to the side. In a test, `InvokeSwipeItemAsync("Delete")` on a control of the row
  runs an action.

The Counter sample's Shopping page (under Device) has a list to try.

### Placeholders while a page loads

A page that waits for a server shows where its content will be, instead of an empty screen or a turning circle:

```razor
<Card Title="@(run?.Name ?? "Morning run")" Subtitle="@(run?.Distance ?? "10.0 km")" Icon="Icon.Run" IsPlaceholder="@(run is null)" />
```

With `IsPlaceholder` a control draws a grey block for each line of its texts and for each icon and picture, and so does every control in it. So one on
a stack or a whole `List` is enough.

- The blocks are as large as what they stand for, so give the control made-up content of about the right length. An `Image` without a
  `Source` needs a `WidthRequest` and a `HeightRequest`.
- Nobody can tap a placeholder, and VoiceOver and TalkBack skip it. With a `Description`, such as "Loading", they say that instead. One on
  the first placeholder of a page is enough.
- On Wear OS a light runs over the blocks, as in Google's apps. It rests when the user has turned the watch's motions off and on the always-on screen,
  and the preview doesn't show it. ⚠️ Until then it keeps the display busy, so don't leave placeholders on a page whose content can't come: show what is wrong instead.
- A `TestControl` has `IsPlaceholder` too, and a test that taps one fails.

The Counter sample's Loading page (under Device) has both, and its Weather page the placeholders.

### Pull to refresh

A `List` with a `Refreshing` handler loads its rows again when the user pulls it down at its top. A spinner stays above the rows
until the handler's task has ended:

```razor
<List Refreshing="LoadNewerAsync">
    @* The rows *@
</List>
```

- `IsRefreshing="true"` shows the same spinner for what the app loads by itself, such as when the page opens.
- Scrolling back up loads nothing, not even with a fling that goes beyond the top: a pull starts where the list already is at its top.
- On Wear OS only a finger pulls. On an Apple Watch the crown does too, with about a whole turn beyond the top, because a `List` there
  doesn't tell the two apart.
- ⚠️ Nothing on the screen says that the list can be pulled, and not everybody can do it, so offer a button too.
- On Wear OS, in a tab of a vertical `TabView`, a pull at the top of the `List` refreshes, and doesn't turn back to the tab before it.
- An error in the handler goes where [the others](#errors) go, and the spinner disappears.
- Neither SwiftUI nor the stable Wear Compose has this for a watch, so the gesture is Watchious's own. On Wear OS it becomes
  Material's with Wear Compose 1.8 (https://github.com/Kebechet/Watchious/issues/106).
- In the preview the mouse pulls the list down. In a test, `PullToRefreshAsync()` on the `List` does it, and completes once the
  rows are loaded.

The Counter sample's Loading page (under Device) has it.

### Long lists

`@foreach` in a `List` creates every row, in C# and on the watch. For messages or a history of hundreds of items there is `Virtualize`, as in
Blazor: only the rows on the screen and ten before and after them exist, wherever the user scrolls. The list has its whole length from the start.

```razor
<List>
    <Section Header="Messages">
        <Virtualize Items="messages" ItemKey="message => message.Id" RemainingItemsThresholdReached="LoadMoreAsync" Context="message">
            <Card Title="@message.Sender" OnClick="() => Open(message)">
                <Label>@message.Text</Label>
            </Card>
        </Virtualize>
    </Section>
</List>

@code {
    private readonly List<Message> messages = [];

    private async Task LoadMoreAsync() => messages.AddRange(await Server.GetMessagesAsync(messages.Count, 50));
}
```

- `Items` is any list of the app. Change it and let the page render, as with `@foreach`: the user goes on seeing the same rows when others
  are added or removed above them, and new ones show up when the list is at its start.
- `ItemKey` says what stays the same when an item changes, such as its id. Items without it are the same when they are equal, so a
  `record` with a new value would be a new row.
- `RemainingItemsThresholdReached` comes once no more than `RemainingItemsThreshold` items are left below the screen, 5 unless set, as in
  MAUI's `CollectionView`. It comes once for each length of the `Items`, so a load that adds nothing ends it until the user has scrolled
  back up and down again.
- Several controls for one item are below each other in one row.
- With the first 1,000 rows of a list with an icon and a text, the watch gets 2 KB instead of 155 KB, and C# takes a hundredth of the time.
- ⚠️ What a component in a row remembers, such as an opened detail, is gone once the row is far off the screen. Keep it in the item.
- ⚠️ A `Transition` of a row doesn't show, as rows come and go by scrolling. A `ToolbarItem` in a row doesn't either.
- ⚠️ Only a `List` leaves rows out. In a `ScrollView` or a stack all of them are there, and `RemainingItemsThresholdReached` loads them all.
- A user who scrolls faster than the watch gets the rows sees empty ones for a moment, as high as they were or as the last one drawn.

The Counter sample's History page is a list of 1,000 walks, of which it loads 100 at a time.

### Scrolling to a row or a control

A chat opens at its newest message, and stays there when more come:

```razor
<List @ref="list" StartsAtEnd="true">
    @foreach (var message in messages)
    {
        <Card @key="message" Title="@message.From">
            <Label>@message.Text</Label>
        </Card>
    }
    <Button Text="Newest" OnClick="() => list.ScrollToEndAsync()" />
</List>

@code {
    private List list = null!;
}
```

With `StartsAtEnd` a `List` or a `ScrollView` follows its end until the user or the page scrolls it away, and again once they
are back there. A page scrolls with:

| Method | Scrolls to |
| --- | --- |
| `ScrollToStartAsync()`, `ScrollToEndAsync()` of a `List` or `ScrollView` | Its start or its end |
| `ScrollToAsync(index)` of a `List` | A row by its number, from 0. Those of a `Section` and a `Virtualize` count too, headers and footers don't |
| `ScrollToAsync(item)` of a `Virtualize` | The row of an item, also one that isn't there yet |
| `ScrollIntoViewAsync()` of any control | The control, in a `List` its whole row. It works in a `List`, in a `ScrollView`, and on a page that scrolls because it is too high |

```csharp
await list.ScrollToAsync(12, ScrollToPosition.Center);
```

- `ScrollToPosition` is MAUI's: `Start`, `Center`, `End`, or `MakeVisible`, which scrolls only as far as needed and is the
  default.
- The task ends when the row is there, or when the user takes over with a finger or the crown. Behind another page it waits
  until the page is back.
- `isAnimated: false` goes there at once, and so does every scroll with the watch's setting for less motion. On Wear OS a row
  that is far away gets there with a jump and moves only the last part.
- ⚠️ A scroll to a row that was just added needs the row on the watch: call it from an event handler, which renders the page by
  itself, or call `StateHasChanged()` first.
- In a `TestWatch` a scroll is there at once, and a `Virtualize` has the rows around the item then.

The Counter sample has a Chat page, and its History page scrolls to the longest of 1,000 walks.

### Rows that scroll to the side

A `ScrollView` with a horizontal `Orientation` has its controls beside each other, and the user scrolls them with a finger:

```razor
<List>
    <ScrollView Orientation="ScrollOrientation.Horizontal">
        @foreach (var aisle in aisles)
        {
            <Button @key="aisle" Text="@aisle" Size="ButtonSize.Compact" OnClick="() => Show(aisle)" />
        }
    </ScrollView>
    @* The rows *@
</List>
```

- It is a control on a page, such as a row of a `List`. It is as wide as its place and as high as its content. Beside others in
  an `HStack`, or with `HorizontalOptions` other than `Fill`, it is no wider than its content.
- A control in it is as wide as it wants, but no wider than the view, so a long text wraps. Controls that don't fill the view
  are in its middle. For your own `Spacing`, put an `HStack` around them.
- A short text makes a narrow button. A finger needs 48 dp on Wear OS, so give it a `MinimumWidthRequest="50"`.
- Where nothing is beside it, and neither it nor what it is in has a `Background`, the controls scroll up to the screen's edges.
- `StartsAtEnd` and the methods above work in it too. `ScrollIntoViewAsync` of a control in it also scrolls the page until the
  control is on the screen.
- On Wear OS a swipe to the right at its start still goes back, and the crown scrolls the page around it.
- ⚠️ Don't put one in the row of a `SwipeView`: both would want the same swipe. For whole pages beside each other use a
  [`TabView`](#paged-screens).
- Write its controls with a `@foreach`: a `Virtualize` has its rows below each other here too.

The Counter sample's Shopping page chooses an aisle with one.

### Paged screens

A `TabView` holds pages that the user turns, such as a workout's metrics, its laps and its buttons. It fills the page, and dots
tell which `Tab` is shown:

```razor
<TabView @bind-SelectedIndex="shown">
    <Tab>
        <Label Style="TextStyle.LargeTitle">5:12</Label>
        <Label>142 bpm</Label>
    </Tab>
    <Tab Title="Laps">
        <List>…</List>
    </Tab>
    <Tab BackgroundColor="Colors.MidnightBlue">
        <Button Text="Pause" OnClick="Pause" />
        <Button Text="Metrics" OnClick="() => shown = 0" />
    </Tab>
</TabView>
```

- **`Style`**: with `TabViewStyle.VerticalPage`, the default, the tabs are above each other, and the crown or a swipe up or down turns
  them. With `HorizontalPage` they are side by side, for a swipe to the left or right.
- **`SelectedIndex`** is the shown tab, from 0. Setting it turns to another tab, and with `@bind-SelectedIndex` it follows the user. A
  page can't keep the user from turning; use `IsEnabled="false"` for that, which disables what is in the tabs too.
- **A `Tab` has all that a page has:** its controls are in the middle of the screen unless their options place them, and it can hold a
  `List` or `ScrollView`, `ToolbarItem`s, a `Title` and a background. The page's own `ToolbarItem`s, title and background show on every
  tab, except where the tab has its own title or background.
- **A `List` or `ScrollView` in a vertical tab scrolls to its end first.** The crown stops there, and the next turn shows the next tab. On
  Wear OS a quick turn over several tabs also stops at one with a list.
- **Going back on Wear OS** from a page with horizontal tabs: a swipe from the left edge of the first tab, or the button at the watch's
  side. A swipe that starts elsewhere belongs to the tabs.

The Counter sample's Tabs page has three vertical tabs, and its Week page, which the last tab opens, horizontal ones.

### Toolbar items

A `ToolbarItem` is an action of the whole page. The page says what it is and how much it matters, and each watch shows it where its
apps have such actions:

```razor
<List>
    ...
</List>
<ToolbarItem Icon="Icon.Plus" Text="Lap" OnClick="AddLap" />
<ToolbarItem Icon="Icon.Settings" Text="Settings" Placement="ToolbarItemPlacement.TopTrailing" OnClick="ShowSettingsAsync" />
```

| `Placement` | watchOS | Wear OS |
|---|---|---|
| `Primary` (the default): the page's main action | the middle of the bar at the bottom | the edge button |
| `TopLeading`, `TopTrailing` | the top left and top right corner; on an opened page `TopLeading` takes the place of the back button, and the swipe from the left edge still goes back; on a [modal page](#modal-pages) that of the close button | a row of buttons above the page's content |
| `Bottom` | beside the main action | a row of buttons below the page's content |

- An item shows its `Icon` (or one platform's own, `AppleSymbol` or `MaterialIcon`), or else its `Text`. With an `Icon`, the `Text` is
  what VoiceOver and TalkBack say, unless it has a `Description` ([Accessibility](#accessibility)).
- An item can be anywhere in the page's markup, and it takes no place there. `@if` and `IsVisible` add and remove it, `IsEnabled`
  disables it, and so does a disabled control around it.
- A page has one item in each of the first three places. Each further one there is shown like `Bottom`.
- `Primary` is also what Double Tap does on an Apple Watch, and the one-handed gesture on a Wear OS watch that has one, while the
  button is on the screen.

### Gauges

A `Gauge` shows where a `Value` is between `From` (0) and `Through` (1). A value outside of them is shown at the nearer end:

```razor
<Gauge Value="@heartRate" From="40" Through="180" Text="Heart rate" CurrentValueText="@heartRate.ToString()"
       MinimumText="40" MaximumText="180" Style="GaugeStyle.Circular" />
```

| `Style` | What it is | Its texts |
|---|---|---|
| `Circular` | A ring that is open at the bottom | `CurrentValueText` inside, `MinimumText` and `MaximumText` or else `Text` in the gap |
| `CircularCapacity` | A closed ring that fills up | `CurrentValueText` or else `Text` inside |
| `Linear`, `Automatic` | A bar | `MinimumText` or else `CurrentValueText` before it, `MaximumText` after it |
| `LinearCapacity` | A bar that fills up | `Text` above, `CurrentValueText` below, `MinimumText` and `MaximumText` at its ends |

On an Apple Watch `Circular` and `Linear` mark the value with a dot, on Wear OS they fill up to it. VoiceOver and TalkBack say `Text`
in every style. It is for a value that goes up and down; `ProgressView` is for something that gets done.

### Shapes

Rings, lines and other forms, drawn alike on both watches and in the preview, under MAUI's names. They need a
`@using Watchious.Controls.Shapes`:

```razor
<ZStack Description="Move, 70 percent">
    <Ellipse Stroke="Colors.DarkRed" StrokeThickness="12" WidthRequest="110" HeightRequest="110" />
    <Arc SweepAngle="252" Stroke="Colors.Red" StrokeThickness="12" StrokeLineCap="PenLineCap.Round"
         WidthRequest="110" HeightRequest="110" Animation="Animation.Default" />
</ZStack>
```

| Shape | Its form |
|---|---|
| `Rectangle` | the whole control |
| `RoundRectangle` | the same with a `CornerRadius`: one for all corners, or `new(topLeft, topRight, bottomLeft, bottomRight)` |
| `Ellipse` | a circle, or an ellipse in a control that isn't a square |
| `Arc` | a part of an ellipse from `StartAngle` on, `SweepAngle` degrees long. 0 is at the top, and it goes clockwise, or with a negative `SweepAngle` the other way. MAUI has none |
| `Line` | from `X1`, `Y1` to `X2`, `Y2` |
| `Path` | what its `Data` says, in the language of SVG files: `M`, `L`, `H`, `V`, `C`, `S`, `Q`, `T`, `A` and `Z`, in small letters relative to the last point. `Aspect` fits it into the control: `None`, `Fill`, `Uniform` or `UniformToFill` |

- A shape shows only what has a brush, a [color or a gradient](#colors-and-backgrounds): its inside with `Fill`, its outline with `Stroke`.
- The outline is `StrokeThickness` wide (1) and drawn within the control's size, so a ring never goes beyond its `WidthRequest`.
  `StrokeDashArray="@([4, 2])"` makes it a dashed one, in multiples of the thickness. `StrokeLineCap` and `StrokeLineJoin` are for its ends
  and corners.
- `Rectangle`, `RoundRectangle`, `Ellipse` and `Arc` are 40 wide and high without a `WidthRequest` and `HeightRequest`. With
  `HorizontalOptions="LayoutOptions.Fill"` they are as wide as there is space. A `Line` or a `Path` is as large as its points need.
- With an [`Animation`](#animations) a shape moves to its new form, thickness and colors. A `Path` does if the new `Data` has the same
  commands as the old one, with other numbers. Else the new one is there at once.
- A shape isn't mirrored where the [layout runs from right to left](#right-to-left-layout).
- Wear OS wants most of its [dimmed screen](#the-always-on-screen) black: there the outline is at most 2 wide, and a shape that only has a
  `Fill` is a thin outline.
- VoiceOver and TalkBack don't know what a shape means. Give the one that says something, or the stack around it, a `Description`.

In a page with that `@using`, `Path` could also be .NET's own class for files in the page's C#. Write `System.IO.Path` there.

### Drawing with C#

What the [shapes](#shapes) can't show, such as a dial or a small game, C# can draw on a canvas, with MAUI's `GraphicsView`,
`IDrawable` and `ICanvas`. They need a `@using Watchious.Controls.Graphics`:

```razor
<GraphicsView Drawable="@(new Compass(degrees: 40))" WidthRequest="120" HeightRequest="120" Description="North is 40 degrees to the right" />

@code {
    private sealed class Compass(float degrees) : IDrawable
    {
        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            var center = dirtyRect.Center;
            canvas.StrokeSize = 4;
            canvas.DrawCircle(center, 58);
            canvas.Rotate(degrees, center.X, center.Y);
            canvas.DrawString("N", center.X, 24, HorizontalAlignment.Center);
        }
    }
}
```

- The `WidthRequest` and the `HeightRequest`, 100 without them, are the size of the picture, and the `dirtyRect` that `Draw`
  gets. On a watch with less room the whole picture gets smaller, and larger with `HorizontalOptions="LayoutOptions.Fill"`, as
  far as its height allows.
- `Draw` runs each time the page is drawn. When something else has changed, such as a sensor's value, call the control's
  `Invalidate()`. Each time the whole picture goes to the watch's own code, so draw it no more often than needed, and leave out
  what one can't see.
- What there is: `DrawLine`, `DrawRectangle`, `DrawRoundedRectangle`, `DrawEllipse`, `DrawCircle`, `DrawArc` and `DrawPath` for
  outlines, the same with `Fill` for filled forms, `SetFillPaint` for gradients, `DrawString` for texts, `ClipRectangle` and
  `ClipPath`, `Rotate`, `Scale` and `Translate`, `Alpha`, `SaveState` and `RestoreState`.
- What MAUI has beyond that is missing: shadows, pictures, patterns, blend modes, the size of a text, `SubtractFromClip` and the
  touches of a `GraphicsView`. `OnTapped` and the other [gestures](#taps-long-presses-and-swipes) work as on every control.
- ⚠️ The angles of an arc are MAUI's: 0 is at three o'clock, and they go counterclockwise, so 90 is at the top. An arc from 90
  to -270 is a whole ring here, where MAUI draws nothing.
- Lines, forms and texts are white from the start, as most pages are black. MAUI's lines and texts are black.
- `DrawString` with a `y` alone puts the letters on that line. With a `width` and `height` the text gets new lines, and goes on
  beyond a rectangle that is too low for it. Its size doesn't follow the user's text size, so check it on the smallest watch.
  `new Font("Bebas")` is a [font of the app's own](#fonts-of-your-own).
- A drawing isn't mirrored where the [layout runs from right to left](#right-to-left-layout), and an [`Animation`](#animations)
  moves only the control, not what is drawn in it.
- On the [dimmed screen](#the-always-on-screen) a drawing is darker on Wear OS, as a picture is. Draw less there: the sample's
  Clock page has thinner hands on it, and no second hand.
- VoiceOver and TalkBack can't read it, so give it a `Description`.

### Charts

A `Chart` shows values as lines, areas, bars and points. Its marks have the names of Apple's Swift Charts, and it looks alike on
both watches and in the preview. It needs a `@using Watchious.Controls.Charts`:

```razor
<Chart Description="Heart rate, from 96 to 171">
    <AreaMark Items="samples" X="sample => sample.Time" Y="sample => sample.BeatsPerMinute" Fill="fading" IsSmooth="true" />
    <LineMark Items="samples" X="sample => sample.Time" Y="sample => sample.BeatsPerMinute" Stroke="Colors.Red" IsSmooth="true" />
    <RuleMark Y="160" Text="Zone 4" StrokeDashArray="[4, 3]" />
</Chart>
```

| Mark | What it shows |
|---|---|
| `LineMark` | a line from item to item. An item whose `Y` is null leaves a gap in it |
| `AreaMark` | what is below such a line, or with `YEnd` what is between two of them |
| `BarMark` | a bar for each item, up from 0, or to the right with a category as its `Y`. Bars at the same place are on top of each other. With `XEnd` or `YEnd` a bar goes from one value to the other, such as a phase of sleep. `ItemFill` gives one of them a color of its own |
| `PointMark` | a point for each item |
| `RuleMark` | a line across the whole chart, at an `X` or a `Y`, with a `Text` beside it |

- An axis is one of numbers, of dates and times, of times of the day, of durations, or of categories: texts or the values of an
  enum, in the order in which the items have them. All marks of a chart share both axes.
- The chart finds the ends of the axes and the values to write beside them. `XFrom`, `XThrough`, `YFrom` and `YThrough` set the
  ends, `XFormat` and `YFormat` how the values are written (`"HH:mm"`, `"0 km"`), and `ShowsXAxis="false"` and
  `ShowsYAxis="false"` leave them out. They are in the user's language. Where they have no room beside each other, only every
  second or third one is there.
- It is as wide as there is room and 100 high without a `WidthRequest` and a `HeightRequest`.
- A list that gets longer, such as the heart rate of a running workout, needs nothing more than the page being drawn again
  (`StateHasChanged`). Of a line with thousands of items only what the screen can show goes to the watch's own code.
- The chart isn't mirrored where the [layout runs from right to left](#right-to-left-layout), and its marks move to new values
  at once, also with an [`Animation`](#animations).
- On Wear OS's [dimmed screen](#the-always-on-screen) the areas are gone, the bars are only outlines and the lines are thin.
- VoiceOver and TalkBack can't read it, so give it a `Description` with what matters: the lowest and the highest value, or
  today's.

It has no values to select by touch, no scrolling and no pie. For those the Apple Watch has Swift Charts, in [a view of your
own](#native-views), as the sample's `LineChart` is one.

### Maps

A `Map` shows where the user is, places, and the way of a walk: Apple's map on an Apple Watch and Google's on Wear OS, with the names of
MAUI's `Map`, `Pin` and `Polyline`. It is in the optional package `Kebechet.Watchious.Controls.Maps`, since it loads MapKit or Google's
library into the app:

```xml
<PackageReference Include="Kebechet.Watchious.Controls.Maps" Version="$(WatchiousVersion)" />
<!-- Only for a map that shows the user. -->
<WatchiousUsageDescription Include="Location" Text="Shows where you are on the map." />
```

```razor
@using Watchious.Controls.Maps

<Map @bind-IsFollowingUser="isFollowing" Description="Your walk">
    <Polyline Geopath="walk" />
    <Pin Location="car" Label="Car" MarkerClicked="AskAboutCarAsync" />
</Map>
<ToolbarItem Icon="Icon.Location" Text="Follow me" Placement="ToolbarItemPlacement.TopTrailing" IsVisible="!isFollowing" OnClick="() => isFollowing = true" />
```

- Alone on its page or tab it takes the whole screen, under the time and the [`ToolbarItem`s](#toolbar-items). Beside other controls it takes
  the room that they leave, and on a page that scrolls it needs a `HeightRequest`.
- It shows all of its pins and lines. With a `Region` it shows that: `MapSpan.FromCenterAndRadius(station, Distance.FromKilometers(1))`, or
  `MapSpan.FromLocations(places)`. With `@bind-Region` the app also hears what the user has moved it to.
- `IsShowingUser` shows where the user is, and `IsFollowingUser` also keeps the map there. Both ask for the location. A user who moves the map
  away ends the following, which `@bind-IsFollowingUser` tells the app, so that it can offer to go back as above.
- The finger moves the map, and the crown zooms. `IsScrollEnabled` and `IsZoomEnabled` turn that off.
- A `Pin` has a `Label`, which screen readers say too, a `Color`, and `MarkerClicked` for a tap.
- `Geopath` takes the positions of a walk as `IGeolocation` tells them. For one that goes on with the wrist down, see
  [Location](#location). While the walk goes on, only its end goes to the watch's own code for each new position.
- `MapType` chooses between `Street`, `Satellite` and `Hybrid`, which are the pictures from above without and with names. On an Apple Watch
  the system [may show the streets instead](https://developer.apple.com/documentation/mapkit/mapstyle/hybrid), and in the simulator it did.
- On the [dimmed screen](#the-always-on-screen) a Wear OS watch leaves the streets out and shows the pins, the lines and the user as outlines. The map
  still follows the user there. ⚠️ Wear OS 5 and older show the app there only once it uses `IAmbientMode` or `IsAmbient`.
- Give the map a `Description` with what matters about it: a screen reader can't read its streets.
- The [preview](#preview-inspector-and-live-mode) draws a sketch: the pins, the lines and the simulated user over an empty grid. In live mode a
  Wear OS watch shows a box with the name instead, since its host is prebuilt.

⚠️ **Google shows its streets only with a key of the app's own.** Without one, and until the streets have loaded, Wear OS has the same sketch as
the preview, which moves, zooms and follows the user like the map. The build warns about a missing key
([`WATCHIOUS044`](docs/troubleshooting.md#watchious044)).

1. [Create a key](https://developers.google.com/maps/documentation/android-sdk/get-api-key) in a Google Cloud project that has "Maps SDK for
   Android" turned on. Google asks for a billing account there.
2. Restrict the key to the app: its `ApplicationId` and the SHA-1 fingerprint of the certificate that signs it. With Google Play that is Play's own
   certificate. Anyone can read the key in the app's package, so this restriction is what protects it.
3. Give it to the build as `WatchiousGoogleMapsKey`: an environment variable, `-p:WatchiousGoogleMapsKey=...` or a property in the project. Keep it
   out of a public repository.

An app that does without the streets sets `<WatchiousGoogleMapsKey>none</WatchiousGoogleMapsKey>`. An Apple Watch needs no key.

The map has no circles and areas, no traffic, and no event for a tap beside the pins, and it always has the north at the top. The address of
a position and the watch's own map app are in [another package](#places).

### Dialogs

`IDialogService` asks the user something, with the methods of MAUI's `Page`: inject it into a page, or into any other class.

```razor
@inject IDialogService Dialogs

<Button Text="Delete" OnClick="DeleteAsync" />

@code {
    private async Task DeleteAsync()
    {
        var isDeleting = await Dialogs.DisplayAlertAsync("Delete this workout?", "It can't be undone.", "Delete", "Cancel", isDestructive: true);
        if (isDeleting)
        {
            // …
        }
    }
}
```

| Method | watchOS (SwiftUI) | Wear OS (Compose) | Answer |
|---|---|---|---|
| `DisplayAlertAsync(title, message, cancel)` | `.alert` | `AlertDialog` with an edge button | |
| `DisplayAlertAsync(title, message, accept, cancel, isDestructive)` | `.alert` | `AlertDialog` with ✓ and ✕ | `true` for accept |
| `DisplayActionSheetAsync(title, cancel, destructive, buttons)` | `.confirmationDialog`, whose ✕ is cancel | `AlertDialog` with a list of buttons | The text of the chosen button |
| `DisplayPromptAsync(title, message, accept, cancel, placeholder, maxLength, keyboard, initialValue)` | A sheet with a `TextField`, whose ✕ is cancel | `AlertDialog` with a text field, ✓ and ✕ | The text, or `null` for cancel |
| `DisplayConfirmationAsync(kind, text, duration)` | The host's own, with an SF Symbol | `SuccessConfirmationDialog`, `FailureConfirmationDialog` or `OpenOnPhoneDialog` | None: it closes by itself |

- ⚠️ **Wear OS shows accept and cancel as ✓ and ✕**, as its own dialogs do; only TalkBack reads their texts. So let the title ask
  what they answer ("Delete this workout?", not "Workout"), or use an action sheet, which shows its texts on both watches.
- Closing a dialog in the watch's own way (a swipe or the back button on Wear OS) is the answer of its cancel button.
- One dialog shows at a time; another one waits until it is answered. A tap on the page behind an open dialog does nothing.
- A destructive button is red on watchOS, and has the theme's `Error` color on Wear OS.

A confirmation tells the user how something went, after a tap on "Save" for example, and closes by itself:

```razor
await Dialogs.DisplayConfirmationAsync(ConfirmationKind.Success, "Saved");
await Navigation.GoBackAsync();
```

- `ConfirmationKind` is `Success`, `Failure` or `OpenOnPhone`. The last one only tells that the next step is on the phone; it opens
  nothing there.
- The task completes once the confirmation has closed, so the page above goes back after it. It shows for about 2 seconds on watchOS
  and 4 on Wear OS, or for the `duration` you pass. Wear OS makes that longer when the user's
  accessibility settings ask for more time to read.
- `Success` and `Failure` play their haptic, so don't play one with `IHaptics` too.
- Keep the text short. On a round Wear OS watch it then runs along the screen's edge ("Couldn't connect" just fits); a longer one
  shows in up to three lines.

The Counter sample's Dialogs page has one of each.

### Native views

A control that Watchious doesn't have can be the app's own: a SwiftUI view and a composable, which both hosts
know under one name, and a C# class that brings them to Razor. ⚠️ This is experimental and can change with any version. The
project says that it knows: `<NoWarn>$(NoWarn);WATCHIOUS032</NoWarn>`.
[Watchious.Samples.NativeViews](https://github.com/Kebechet/Watchious/tree/main/samples/Watchious.Samples.NativeViews) has a whole one.

```csharp
public sealed class LineChart : NativeView
{
    [Parameter, EditorRequired]
    public IReadOnlyList<int> Values { get; set; } = [];

    [Parameter]
    public EventCallback<int> OnSelected { get; set; }

    protected override string ViewName => "LineChart";

    protected override void AddNativeAttributes(NativeViewAttributes attributes)
    {
        attributes.Add("Values", string.Join(' ', Values));
        attributes.Add("LineColor", ThemeColors.Primary);
        attributes.AddEvent("selected", args => OnSelected.InvokeAsync(int.Parse(args.Value!)));
    }
}
```

It has the properties that every control has, and Razor shows it as any other: `<LineChart Values="@rates" HeightRequest="80" />`.
Attributes and the values of events are text.

**watchOS:** a Swift file in the project, which the SDK compiles into the host. `NativeViewSource` names the type that registers
the views:

```xml
<WatchiousWatchOSHostSource Include="Platforms/watchOS/LineChart.swift" NativeViewSource="ChartViews" />
```

```swift
import Charts
import SwiftUI

enum ChartViews: WatchiousNativeViewSource {
    static func register() {
        WatchiousNativeViews.register("LineChart") { LineChart(view: $0) }
    }
}

struct LineChart: View {
    let view: WatchiousNativeView

    var body: some View {
        // view.attribute("Values"), view.color("LineColor"), view.dispatch("selected", value: "3")
    }
}
```

**Wear OS:** an Android library, which a Gradle project builds with Kotlin and Compose. An `Initializer` of
[androidx.startup](https://developer.android.com/topic/libraries/app-startup), named in the library's `AndroidManifest.xml`,
registers the views when the app starts:

```kotlin
class ChartViewsInitializer : Initializer<Unit> {
    override fun create(context: Context) {
        WatchiousNativeViews.register("LineChart") { LineChart(it) }
    }

    override fun dependencies(): List<Class<out Initializer<*>>> = emptyList()
}

@Composable
private fun LineChart(view: WatchiousNativeView) {
    // view.attribute("Values"), view.color("LineColor"), view.dispatch("selected", "3"), view.isEnabled, view.isAmbient
}
```

```kotlin
// build.gradle.kts of the library. The app has all of these already, through Kebechet.Watchious.Hosts.WearOS.
dependencies {
    compileOnly(files("${System.getProperty("user.home")}/.nuget/packages/kebechet.watchious.hosts.wearos/<version>/lib/net10.0-android36.0/host-release.aar"))
    compileOnly("androidx.wear.compose:compose-material3:1.7.2")
    compileOnly("androidx.startup:startup-runtime:1.1.1")
}
```

```xml
<!-- Built with the app, by Gradle in its own folder. Or, for one that is built already: -->
<AndroidGradleProject Include="../Charts.WearOS/build.gradle.kts" ModuleName="views" Bind="false" />
<AndroidLibrary Include="../Charts.WearOS/views/build/outputs/aar/views-release.aar" Bind="false" />
```

**Parts.** What is inside such a control, such as the pins on a map, is a `NativePart` each. The native view reads them and draws them itself.
C# sends only what changes: a pin that moves, not all of them.

```csharp
public sealed class Mark : NativePart
{
    [Parameter]
    public double Position { get; set; }

    [Parameter]
    public EventCallback OnChosen { get; set; }

    protected override string PartName => "Mark";

    protected override void AddNativeAttributes(NativeViewAttributes attributes)
    {
        attributes.Add("Position", Position);
        attributes.AddEvent("chosen", _ => OnChosen.InvokeAsync());
    }
}

// In the NativeView, which has the marks as its content: <LineChart Values="@rates"><Mark Position="0.5" /></LineChart>
[Parameter]
public RenderFragment? ChildContent { get; set; }

protected override RenderFragment? Parts => ChildContent;
```

`view.parts` has them on both watches, in their order: `part.name`, `part.id` for a `ForEach` or `key()`, and `attribute`, `color` and
`dispatch` as the view itself.

**The whole screen.** A view that overrides `FillsScreen` with `true` gets the whole screen where it is the only control of its page or tab: under
the time and the page's [`ToolbarItem`s](#toolbar-items), without the page's margins. Beside another control, or with a size, margin or options of
its own, it has its place like any view. `view.isFullScreen` tells which it is.

- On an Apple Watch SwiftUI still keeps it clear of the time and the toolbar. What should be under them, such as a background, uses
  `.ignoresSafeArea()`.
- On a round Wear OS watch keep texts and buttons away from the corners, which nobody sees.

**The crown.** On Wear OS `view.crown { pixels -> … }` is a `Modifier` for the composable that the crown or the bezel should turn. On an Apple
Watch SwiftUI has `digitalCrownRotation`.

- ⚠️ Keep the Gradle project outside the app's folder: .NET for Android takes every `.jar` and `.aar` in it for a library.
- ⚠️ `AndroidGradleProject` needs Gradle 8 until .NET for Android has its
  [fix for Gradle 9](https://github.com/dotnet/android/issues/10737). The Kotlin plugin has to be 2.3 or newer, as the host is
  compiled with Kotlin 2.4.
- A view that takes the height it is given, such as a chart, needs a `HeightRequest` on a page that scrolls.
- On the always-on screen, `isLuminanceReduced` of SwiftUI's environment and `view.isAmbient` say that the screen is dimmed.
- The desktop preview shows a box with the view's name and its parts in its place, and live mode on Wear OS, whose host is prebuilt, one with
  the name. Live mode on an Apple Watch has the app's views; run `-t:WatchiousLive` again after changing the Swift.
- When only one platform has the view, the other shows its name in a Debug build and nothing in a Release build.

## Watch APIs

`Watchious.Essentials` has the watch APIs as C# services, like MAUI Essentials but injected. What an app can do outside its own pages, such
as complications, Tiles, notifications and background work, and what it has to declare for each:
[Outside the app's pages](docs/system-integration.md).

```razor
@inject IHaptics Haptics
@inject IPreferences Preferences

<Button Text="Done" OnClick="() => Haptics.Play(HapticFeedback.Success)" />
```

| Service | watchOS | Wear OS |
|---|---|---|
| `IHaptics` | `WKInterfaceDevice.play`, one haptic per meaning | one vibration per meaning, made of Android's haptic primitives, or on a watch without them of short and long pulses |
| `IVibration` | not on Apple Watch (`IsSupported` is false) | a vibration of a set length, at most 5 seconds |
| `IDeviceInfo` | `WKInterfaceDevice`, model identifier. `WristSide` and `CrownSide` as the user set the watch up | `Build`, round screen, the watch's name. No `WristSide` and `CrownSide` |
| `IBattery` ([more](#battery-and-heat)) | `WKInterfaceDevice` battery (unknown in the simulator), Low Power Mode | the battery broadcast, Battery Saver |
| `IThermalStatus` ([more](#battery-and-heat)) | `ProcessInfo.thermalState` | `PowerManager`'s thermal status |
| `IWaterLock` | `WKInterfaceDevice.enableWaterLock`. ⚠️ watchOS turns Water Lock on only for an app on the screen with a running workout or while it listens to the location, and otherwise does nothing. Only the user can turn it off | not on Wear OS (`IsSupported` is false) |
| `IConnectivity` | Always `Internet`, since [watchOS doesn't tell](https://developer.apple.com/documentation/technotes/tn3135-low-level-networking-on-watchos). A request without a network throws an `HttpRequestException` | `ConnectivityManager` |
| `IPreferences` | `UserDefaults` (suite `watchious`) | `SharedPreferences` (file `watchious`) |
| `ISecureStorage` | the Keychain | AES-GCM with a key in the Android Keystore |
| `IOAuthSignIn` ([more](#signing-in)) | shared code | shared code |
| `IWebAuthenticator` ([more](#signing-in)) | `ASWebAuthenticationSession` | `RemoteAuthClient`: the page opens on the phone |
| `IAppLifecycle` | SwiftUI's scene phase | the activity's lifecycle |
| `IAmbientMode` ([more](#the-always-on-screen)) | `isLuminanceReduced`, and a timer for `AmbientTick` | `AmbientLifecycleObserver`; on Wear OS 5 and older it is turned on only when the app uses the service |
| `ILocalNotifications` | `UNUserNotificationCenter`, shown while the app is open too | a notification channel; `AlarmManager` for a later time, ⚠️ [by default up to an hour late](#watch-apis) |
| `IBackgroundTasks` | background app refresh | `JobScheduler` |
| `IBackgroundTransfers` | background `URLSession` | `JobScheduler` and `HttpClient` |
| `IRuntimeSession` | an extended runtime session | a foreground service with an ongoing activity; `AlarmManager.setAlarmClock` for an alarm |
| `IGeolocation` ([more](#location)) | `CLLocationManager` | `LocationManager`: GPS for `High` and `Best`, else Play services' fused provider, which also takes the phone's position |
| `IAccelerometer`, `IGyroscope`, `IOrientationSensor` | Core Motion | `SensorManager` |
| `IMagnetometer` | not on Apple Watch (`IsSupported` is false) | `SensorManager` |
| `ICompass` | Core Location's heading | the rotation vector's azimuth |
| `IBarometer` | `CMAltimeter` | the pressure sensor |
| `IAltimeter` ([more](#heights-and-steps)) | `CMAltimeter` | the pressure sensor: how far up or down since the start, not the height above sea level |
| `IPedometer` ([more](#heights-and-steps)) | `CMPedometer` | the step counter: steps only |
| `IDeviceMotion` | Core Motion's `gravity` and `userAcceleration` | the gravity and the linear acceleration sensor |
| `IActivityRecognition` ([more](#what-the-user-is-doing)) | `CMMotionActivityManager` | Google Play services' Activity Recognition |
| `IAudioManager`, `IAudioPlayer`, `IAudioRecorder`, `IAudioSource` ([more](#sounds-and-recording)) | `AVAudioPlayer` and `AVAudioRecorder` | `MediaPlayer` and `MediaRecorder` |
| `IMediaPlayer` ([more](#music-and-podcasts)) | `AVQueuePlayer` and the Now Playing framework | Media3: `ExoPlayer` in a `MediaSessionService` |
| `IBluetooth`, `IBluetoothDevice` ([more](#bluetooth-devices)) | Core Bluetooth | `BluetoothLeScanner` and `BluetoothGatt` |
| `IGeocoding`, `IMap` ([more](#places)) | MapKit, and Apple Maps | Android's `Geocoder`, and the map app that the user has |
| `IOffBodySensor` | not on Apple Watch (`IsSupported` is false) | whether the watch is on the wrist: the low-latency off-body sensor |
| `IHardwareButtons` ([more](#extra-buttons)) | not on Apple Watch (`IsSupported` is false) | `KEYCODE_STEM_1` to `KEYCODE_STEM_3`, and `WearableButtons` for where they are |
| `IPermissions` ([more](#asking-for-a-permission)) | each framework's own question: Core Location, `UNUserNotificationCenter`, `AVAudioApplication`, Core Bluetooth, Core Motion | Android's runtime permissions |
| `IDeviceDisplay` | `KeepScreenOn`: an extended runtime session. `MainDisplayInfo`: `WKInterfaceDevice.screenBounds` and `screenScale` | `KeepScreenOn`: `FLAG_KEEP_SCREEN_ON`. `MainDisplayInfo`: `DisplayMetrics`; `MainDisplayInfoChanged` when its density changes |
| `IAppInfo` | the app's Info.plist. `ShowSettingsUI` throws `FeatureNotSupportedException` | `PackageManager`. `ShowSettingsUI` opens the app's page in the settings |
| `ILauncher`, `IBrowser` ([more](#links)) | `openSystemURL`, Handoff | an `ACTION_VIEW` intent, `RemoteActivityHelper` for the phone |
| `IFileSystem` ([more](#files-in-the-app)) | `Library` and `Library/Caches`, and the app's bundle | the app's files and cache folders, and its assets |
| `ITextToSpeech` ([more](#speech)) | `AVSpeechSynthesizer` | `TextToSpeech`. A text of more than 4,000 characters, the most that it takes, is spoken in parts |
| `ISpeechToText` ([more](#speech)) | the watch's own text input, with dictation | the watch's own voice input (`RecognizerIntent`) |
| `IAppleSignInAuthenticator` ([more](#accounts-of-apple-and-google)) | `ASAuthorizationAppleIDProvider` | not on Wear OS (`IsSupported` is false) |
| `ICredentialManager` ([more](#accounts-of-apple-and-google)) | not on Apple Watch (`IsSupported` is false) | Android's Credential Manager |
| `IInAppBilling` ([more](#purchases-and-subscriptions)) | StoreKit 2 | Google Play's Billing Library |
| `IControlToggles`, `IControlToggle` ([more](docs/system-integration.md#controls-in-the-control-center)) | WidgetKit's controls, in the Control Center | ❌ nobody shows them |
| `IWatchFace` ([more](docs/system-integration.md#a-watch-face-for-wear-os)) | ❌ the state is `NotSupported`: Apple allows no faces of apps | Watch Face Push, from Wear OS 6 on |
| `IAppIntent` ([more](docs/system-integration.md#siri-and-shortcuts)) | App Intents: Siri, the Shortcuts app and the Action button | ❌ nobody runs it |
| `IActionButton` ([more](docs/system-integration.md#workouts-on-the-action-button)) | App Intents: the next press of an Apple Watch Ultra's Action button in a workout | ❌ no such button |
| `IPrivateCloudCompute` ([more](docs/ai.md#apples-own-model)) | Foundation Models, with Apple's model on Private Cloud Compute | ❌ `Status` is `NotSupported` |
| `IAccessibilitySettings` ([more](#animations)) | SwiftUI's environment: `accessibilityReduceMotion`, `accessibilityReduceTransparency`, `colorSchemeContrast`, `accessibilityVoiceOverEnabled` | `AccessibilityManager` and the "Remove animations" setting |
| `ISemanticScreenReader` | `AccessibilityNotification.Announcement`, for VoiceOver | an `AccessibilityEvent` of type announcement, for TalkBack |

The names and shapes are MAUI Essentials' where it has the API (`IGeolocation`, `ISecureStorage`, `IAccelerometer`,
`SensorSpeed`...). A sensor or service a watch doesn't have says so in `IsSupported`, and using it anyway throws
`FeatureNotSupportedException`. Location and notifications ask for their permission on first use and throw
`PermissionException` when it's denied, and so do `IPedometer.StartAsync` and, on an Apple Watch, `IAltimeter.StartAsync`; `IPermissions` asks
[at a better time](#asking-for-a-permission). While the user has turned the watch's location off, `IGeolocation`
throws `FeatureNotEnabledException`. The app declares in its project what it asks
for ("Permissions and capabilities" below). ⚠️ The watchOS host builds its location and compass code only with the usage
description `Location`, its barometer, altimeter and pedometer only with `Motion`, and the questions for the microphone and Bluetooth only
with theirs: App Store Connect refuses an app whose code uses them without the text (ITMS-90683). An app made from the template, with neither, went through App Store Connect's
processing without ITMS-90683 (2026-11-25); its watch app references only `CMMotionManager`, which the accelerometer and
gyroscope use and which needs no text. Without the usage description, `IsSupported` is false and using the API throws
`FeatureNotSupportedException` naming it. Events come on the platform's thread, often many times a second for a sensor: a
page updates itself through `InvokeAsync`, and unsubscribes in `Dispose`. A handler that throws doesn't end the app or stop
the other handlers: the exception is logged with the event's name (see [Errors](#errors)).

On Wear OS `SensorSpeed.Fastest` gives at most 200 readings a second from the accelerometer, the gyroscope and the
magnetometer. For more the app needs a permission that Android grants without asking the user, in
`Platforms/WearOS/AndroidManifest.xml`:
`<uses-permission android:name="android.permission.HIGH_SAMPLING_RATE_SENSORS" />`. An app whose
`WatchiousRuntimeSession` runs as a service of the type `health` has it already ("Sessions and alarms" below).

⚠️ **An Apple Watch plays the three navigation haptics** (`NavigationLeftTurn`, `NavigationRightTurn` and
`NavigationGenericManeuver`) only while the app runs a
[background location session](https://developer.apple.com/documentation/watchkit/wkhaptictype/navigationleftturn): while
`IGeolocation` listens with [`Background`](#location). While the app isn't on the screen, it plays any haptic only
during a workout.

⚠️ **Notifications at a time (`NotifyTime`) come up to an hour late on Wear OS by default.** Android 12 and later let an app
set an exact alarm only with a permission, which the app asks for with a property in its project:

| `WatchiousExactAlarms` | The user | For |
|---|---|---|
| `None` (default) | | a notification that may come late |
| `Schedule` | allows it in the watch's settings, which `RequestExactAlarmPermissionAsync()` opens; `CanScheduleExactAlarms` tells whether it's allowed | reminders at a time |
| `Use` | nothing to allow | alarm, timer and calendar apps: Google Play accepts it from no other |

Time a short rest timer in the open app instead, with a haptic at its end. A scheduled notification survives a restart of
the watch on both platforms. On Wear OS one whose time came while the watch was off shows once it is on again, or not at all
with `DropIfMissed`.

**Notification actions.** The app names its kinds of notifications, each with its buttons, on the builder, and one handler
gets what the user does with them:

```csharp
builder.ConfigureNotifications(notifications => notifications.AddCategory(
    "reminder",
    new NotificationAction("done", "Done"),
    new NotificationAction("reply", "Reply") { TextInput = new NotificationTextInput("How was it?") },
    new NotificationAction("open", "Open") { OpensApp = true }));
builder.Services.AddSingleton<INotificationHandler, Reminders>();
```

```csharp
public sealed class Reminders(ILocalNotifications notifications, IPreferences preferences) : INotificationHandler
{
    public Task ShowAsync(int set) => notifications.ShowAsync(new LocalNotification(1, "Next set")
    {
        CategoryId = "reminder",
        Data = new Dictionary<string, string> { ["set"] = $"{set}" },
    });

    public Task OnActionAsync(NotificationActionEventArgs action)
    {
        preferences.Set($"set {action.Data["set"]}", action.Text ?? action.ActionId);
        return Task.CompletedTask;
    }
}
```

An action runs without opening the app, also when the app isn't running; ⚠️ the watch gives it only a few seconds. One with
`OpensApp` opens the app instead, on the notification's `Route` if it has one. A page that only wants to know while it is
shown uses `ILocalNotifications.ActionInvoked` and `NotificationTapped`. `IsDestructive` (red) shows only on watchOS. The
suggested replies of a `NotificationTextInput` go only to Wear OS, whose system decides whether it shows them.

**A notification's own look on an Apple Watch.** The notifications of a category can show a component of the app's own instead
of their title and text, above their actions:

```razor
@inherits NotificationView

<Label Style="TextStyle.Headline">@Notification.Title</Label>
<Label Style="TextStyle.LargeNumeral">@Notification.Data["set"]</Label>
```

```csharp
builder.AddNotificationView<NextSetView>("reminder");
```

- It is also for a server's push with that category, and for a notification of the iPhone app that the watch shows. If the app
  isn't running, watchOS starts it in the background for the view.
- ⚠️ While the app is on the screen, watchOS shows only a banner with the title and the text. Wear OS has no such views and
  always shows these two, so a notification needs both of them anyway.
- With `isInteractive: true` the view's own buttons work. Keep them to
  [something simple](https://developer.apple.com/documentation/watchos-apps/customizing-your-long-look-interface). A tap beside them then
  no longer opens the app, so give the notification an action that does.
- It is as high as its content, and the user scrolls it together with the actions: leave out `List` and `ScrollView`.
- An app can have views for 12 categories. If one fails, the user sees the title and the text, and the app's log the error.
- The [preview](#preview-inspector-and-live-mode) shows the view in the notification. Live mode shows the watch's own look.

**Kinds of notifications.** A channel is a kind of notification with its own level and sound. On Wear OS the user can mute
each in the watch's settings. Another overload gives the app's services, for [translated names](#localization).

```csharp
builder.ConfigureNotifications(notifications => notifications
    .AddChannel(new NotificationChannel("reminders", "Reminders") { Level = NotificationInterruptionLevel.TimeSensitive })
    .AddChannel(new NotificationChannel("tips", "Tips") { Level = NotificationInterruptionLevel.Passive }));

await Notifications.ShowAsync(new LocalNotification(1, "Tablets", "Two, after breakfast", today.AddHours(8))
{
    ChannelId = "reminders",
    Repeat = NotificationRepeat.Daily,
});
```

- ⚠️ Android keeps a channel's level and sound from the first time the app ran with it. To change them, use another Id.
- ⚠️ `TimeSensitive` and `Critical` get through a Focus on watchOS only with their entitlement:
  `<WatchiousEntitlement Include="TimeSensitiveNotifications" />` and `CriticalAlerts` (Apple has to approve the second). On
  Wear OS both are like `Active`.
- `Repeat` is `Daily`, `Weekly` or `Interval` (with a `RepeatInterval` of at least a minute). Daily and weekly ones keep
  their time of day through daylight saving and in another time zone. `GetPendingAsync()` lists what hasn't come yet.
- `Subtitle`, `ImagePath` and `Group`, which stacks notifications, work on both watches. A chat (`Messages`) shows only on
  Wear OS.

**Notifications of the app's phone part.** Wear OS shows them on the watch too. If the watch app shows the same ones itself,
turn that off with `<WatchiousBridgePhoneNotifications>false</WatchiousBridgePhoneNotifications>`. With the same
`DismissalId` on both, dismissing one dismisses the other. On Apple devices, one that the iPhone app shows comes to the
watch when the iPhone is locked or its screen is off and the watch is worn
([Apple's rules](https://developer.apple.com/documentation/watchos-apps/taking-advantage-of-notification-forwarding)), and
one that the watch app schedules shows only on that watch. So let one of the two schedule a reminder, not both.

**Work while the app is closed**, such as a sync, is a class the app adds on the builder and schedules by its name:

```csharp
builder.AddBackgroundTask<SyncTask>("sync");

public sealed class SyncTask(HttpClient http) : IBackgroundTask
{
    public Task RunAsync(CancellationToken cancellationToken) => ...
}
```

```csharp
BackgroundTasks.Schedule(new BackgroundTaskRequest("sync", TimeSpan.FromMinutes(30)) { Repeats = true, RequiresNetwork = true });
```

- ⚠️ The watch decides when it runs: later than asked for, and on watchOS only while the app isn't on the screen. It can
  repeat every 15 minutes at the most. watchOS allows about four runs an hour to an app with a complication on the watch
  face, and fewer to others.
- ⚠️ It has only a few seconds on watchOS. The token is cancelled when the time is up.
- Schedule a repeating task at every start of the app: the same request again changes nothing, and Android forgets the tasks
  of an app that was force stopped.

<a id="downloads"></a>**Downloads and uploads that go on while the app is closed**, for files that take longer than the app is on the screen:

```csharp
builder.AddBackgroundTransferHandler<EpisodeDownloaded>();

public sealed class EpisodeDownloaded(IEpisodes episodes) : IBackgroundTransferHandler
{
    public Task OnFinishedAsync(BackgroundTransferResult result, CancellationToken cancellationToken) => ...
}
```

```csharp
var id = await BackgroundTransfers.EnqueueDownloadAsync(uri, Path.Combine(FileSystem.AppDataDirectory, "episode.mp3"));
```

- The handler hears how each transfer ended, also when the watch started the app only for that. `result.IsSuccess` is false for
  a status such as 404 or 500, which the watch doesn't try again.
- After a lost connection the watch goes on by itself, for up to seven days. A download goes on where it stopped if the server
  sends an `ETag` and answers `Range`.
- `RequiresUnmeteredNetwork` waits for a network such as Wi-Fi. On Wear OS, a transfer of over 5 MB also asks for Wi-Fi by
  itself while the watch is online through the phone's Bluetooth.
- ⚠️ Android ends a job after about ten minutes, and an upload can't go on where it stopped. Send large uploads in parts.
- The preview runs a transfer at once.

**Sessions and alarms.** `IRuntimeSession` keeps the app running after the user lowers the wrist, for one thing they
started. An app has one kind of session, as watchOS allows no more, and its project names it:

```xml
<WatchiousRuntimeSession>Mindfulness</WatchiousRuntimeSession>
```

| `WatchiousRuntimeSession` | For | Apple Watch | Wear OS |
|---|---|---|---|
| `SelfCare` | a short exercise, such as brushing teeth | 10 minutes, ends when the user leaves the app | until `Stop()` |
| `Mindfulness` | meditation | an hour, ends when the user leaves the app | until `Stop()` |
| `PhysicalTherapy` | stretching and strengthening | an hour, also behind other apps | until `Stop()` |
| `SmartAlarm` | waking the user | 30 minutes from its `StartAt`, at most 36 hours ahead | 30 minutes from its `StartAt` |

```csharp
Session.Expiring += OnExpiring;   // the time is almost up
Session.Ended += OnEnded;         // args.Reason: Stopped, Expired, LeftApp, System or Failed
await Session.StartAsync();

// An app with <WatchiousRuntimeSession>SmartAlarm</WatchiousRuntimeSession>
await Session.StartAsync(new RuntimeSessionRequest { StartAt = wakeUpAt, Text = "Wake up", Route = Routes.Alarm() });
```

An alarm comes also when the app is closed. It rings, which taps the wrist again and again, until the user stops it on the
watch or the app calls `Stop()`. To wait for a good moment first, such as light sleep, register an
`IRuntimeSessionHandler`: it runs at `StartAt`, and the app then calls `NotifyUser()` within the 30 minutes. The alarm rings
by itself when they are over.

- ⚠️ `StartAsync` works only while the app is on the screen, also for an alarm.
- ⚠️ App Store review checks that the app is that kind of app, and Google Play asks for a declaration of the foreground service
  (type `health`, or `systemExempted` for `SmartAlarm`; `WatchiousRuntimeSessionServiceType` sets another one). Google Play
  accepts the exact alarm permission that `SmartAlarm` adds (`USE_EXACT_ALARM`) from alarm and calendar apps only; with
  `WatchiousExactAlarms` set to `Schedule` the user allows it instead.
- ⚠️ watchOS shows its own alarm screen, without the app's `Text`, and forgets an alarm when the app is updated. The app hears
  that as `Ended` with `Failed` when it opens next.
- ⚠️ Wear OS doesn't let an alarm open its app. It turns the screen on, vibrates and shows a notification with Stop, which opens
  the app at `Route` when tapped. `StartAsync` asks for the notification permission, and throws `PermissionException` for an
  alarm without it. Another kind of session then runs without its ongoing activity on the watch face.
- Wear OS sets an alarm again after a restart of the watch.
- The preview logs what the session does. `dotnet run -f net10.0 -- --session-seconds=20` shortens it, to see `Expiring` and
  `Ended` soon.

⚠️ **`KeepScreenOn` works differently on watchOS.** Wear OS keeps the screen on. watchOS can't stop the screen from
dimming when the wrist goes down; there `KeepScreenOn` keeps the app running and on screen in the same session as
`IRuntimeSession`, of the kind that `WatchiousRuntimeSession` names, `SmartAlarm` excepted. Without one, setting it throws
`FeatureNotSupportedException`. When the session ends, `KeepScreenOn` reads false again. App Store review checks that the
app is that kind of app; a workout keeps its app
running anyway (`Kebechet.Watchious.Health`).

Each host registers its platform's implementations before the app's `CreateWatchiousApp` runs, so an app (or a
test) can replace any of them with its own registration. WatchKit, which .NET for iOS has no bindings for,
is reached through small C functions in the SwiftUI host (`platforms/watchOS/Host/Essentials.swift`).

### Apple's and Google's own APIs

For what no service above has, an app calls the platform itself, in C#. Code in `Platforms/WearOS` has all of Android and, as NuGet packages,
AndroidX and Google Play services. Code in `Platforms/watchOS` has Apple's frameworks through the C# bindings of .NET for iOS:

```csharp
// Platforms/watchOS/Pedometer.cs
using CoreMotion;

public sealed class Pedometer : IPedometer
{
    public bool IsAvailable => CMPedometer.IsStepCountingAvailable;
}
```

CI calls each of these frameworks in the watchOS simulator, with every change and with each new version of .NET for iOS
(`FrameworkTests.cs` in `tests/Watchious.Device.Tests`):

| Framework | Simulator | Apple Watch SE 3 | Good to know |
|---|---|---|---|
| Foundation | ✅ | ✅ | |
| HealthKit | ✅ | ✅ | needs `<WatchiousEntitlement Include="HealthKit" />`; `Kebechet.Watchious.Health` has workouts and heart rate |
| CoreMotion | ✅ | ✅ | |
| CoreLocation | ✅ | not tried yet | no regions, beacons or significant changes on a watch |
| AVFoundation | ✅ | not tried yet | `Kebechet.Watchious.Audio`, `Kebechet.Watchious.Media` and `ITextToSpeech` use it; no camera |
| CoreBluetooth | ✅ | not tried yet | `Kebechet.Watchious.Bluetooth` uses it; a watch connects to devices, but can't be one itself (`CBPeripheralManager`) |
| StoreKit | ✅ | not tried yet | only the older API, which Apple has deprecated. The newer one is for Swift only; `Kebechet.Watchious.InAppBilling` uses it |
| AuthenticationServices | ✅ | not tried yet | `IWebAuthenticator` and `Kebechet.Watchious.Authentication` use it: `ASWebAuthenticationSession` and Sign in with Apple |
| CloudKit | ✅ | not tried yet | records without a server; reading from iCloud needs an iCloud container in the app's provisioning profile |
| UserNotifications | ✅ | not tried yet | `ILocalNotifications` covers most of it |
| WatchConnectivity | ✅ | not tried yet | `Kebechet.Watchious.Messaging` uses it |
| Security | ✅ | not tried yet | the keychain, as `ISecureStorage` does |

- ⚠️ **The bindings are made for the iPhone, so they also have APIs that a watch lacks.** The build warns about each one that the app
  calls ([`WATCHIOUS035`](docs/troubleshooting.md#watchious035)).
- **A framework for Swift only**, such as WidgetKit, or one without bindings, such as WatchKit, needs a little Swift: a
  [native view](#native-views), a [host extension](#system-callbacks-for-your-own-package), or for a widget [an extension of the
  app](docs/system-integration.md#a-widget-of-your-own-on-an-apple-watch).
- **A NuGet package with native code** works on an Apple Watch when it brings a static library for iOS
  (`runtimes/ios-arm64/native/*.a`): the build relabels it for watchOS. So does an app with a library of its own in a
  `NativeReference`, whose settings (`ForceLoad`, `Frameworks`, `WeakFrameworks`, `LinkerFlags`) work as for an iPhone app. ⚠️ An iOS
  framework (`.framework`, `.xcframework`) isn't linked.

### Permissions and capabilities

The app says once, in its project, what it asks the watch for:

```xml
<ItemGroup>
  <WatchiousUsageDescription Include="Location" Text="Shows where you are on the map." />
  <WatchiousUsageDescription Include="Motion" Text="Counts your steps." />
</ItemGroup>
```

On watchOS the text goes into Info.plist, and watchOS shows it when it asks the user. On Wear OS the item becomes the
permissions in the manifest. `<WatchiousEntitlement Include="HealthKit" />` and `<WatchiousBackgroundMode Include="audio" />`
do the same for watchOS's entitlements and background modes. The build warns about a service whose declaration is missing
(`WATCHIOUS013`). All names, and how they go together with an `Info.plist` or a manifest of the app's own:
"Permissions and capabilities" in [`Kebechet.Watchious.Sdk`'s README](src/Watchious.Sdk/README.md#permissions-and-capabilities).

### Battery and heat

An app that fetches, records or draws a lot does less when the user wants the watch to last, or when the watch is hot:

```razor
@implements IDisposable
@inject IBattery Battery
@inject IThermalStatus ThermalStatus

@code {
    protected override void OnInitialized()
    {
        Battery.EnergySaverStatusChanged += OnEnergySaverStatusChanged;
    }

    public void Dispose()
    {
        Battery.EnergySaverStatusChanged -= OnEnergySaverStatusChanged;
    }

    private bool ShouldSave => Battery.EnergySaverStatus == EnergySaverStatus.On || ThermalStatus.State >= ThermalState.Serious;

    private void OnEnergySaverStatusChanged(object? sender, EnergySaverStatusChangedEventArgs e)
    {
        _ = InvokeAsync(StateHasChanged);
    }
}
```

- `BatteryInfoChanged` comes when the level, the state or the power source changes, and `IThermalStatus.StateChanged` when the watch gets
  warmer or cooler.
- ⚠️ watchOS tells no app about its battery, so Watchious reads it every ten seconds while `BatteryInfoChanged` has a handler. An app that
  isn't on the screen and has no session gets no event, on Wear OS once Android freezes it.
- The events cost nothing while nobody listens.

### Links

A link belongs on the phone: hardly any watch has a browser. `ILauncher.OpenOnPhoneAsync` sends it there, such as a "read more" or the phone
app's page in its store:

```csharp
var result = await Launcher.OpenOnPhoneAsync(new Uri("https://example.com/article"));
text = result switch
{
    OpenOnPhoneResult.Opened => "Open on your phone",
    OpenOnPhoneResult.Offered => "Tap Safari in your iPhone's app switcher",
    _ => "Keep your phone near and try again",
};
```

- Wear OS opens the link on the paired phone, also on an iPhone: `Opened`. `Failed` means that no phone is near, or that it has nothing for the
  link.
- ⚠️ watchOS lets no app open something on the iPhone. The watch offers the page there with Handoff: `Offered`. It stands at the bottom of the
  iPhone's app switcher as long as the watch app is on the screen, for ten minutes at most, so tell the user where to look.

On the watch itself, `ILauncher.OpenAsync` opens a link with another app and returns false when there is none: `tel:` calls and `sms:` writes a
message. An Apple Watch knows only these two, and the links of other watch apps (universal links); for other web pages watchOS tells the user to
use the iPhone. `CanOpenAsync` asks without opening. ⚠️ Android shows an app only the apps it looks for. The host names the common links; add
the scheme of another app to your `Platforms/WearOS/AndroidManifest.xml`:

```xml
<queries>
  <intent>
    <action android:name="android.intent.action.VIEW" />
    <data android:scheme="spotify" />
  </intent>
</queries>
```

`IBrowser.OpenAsync` shows a page in the watch's browser, and returns false without one, as on every Apple Watch.

### Signing in

Nobody types a password on a watch, and Google Play doesn't accept an app that asks for one there. `IOAuthSignIn` gets the tokens in three other
ways, keeps them in `ISecureStorage` and renews them:

```csharp
builder.Services.AddOAuthSignIn(options =>
{
    options.ClientId = "my-watch-app";
    options.Scope = "openid offline_access";
    options.AuthorizationEndpoint = new Uri("https://login.example.com/authorize");                  // for the browser
    options.DeviceAuthorizationEndpoint = new Uri("https://login.example.com/device_authorization"); // for a code
    options.TokenEndpoint = new Uri("https://login.example.com/token");
});
```

**In a browser.** A Wear OS watch opens the server's sign-in page on the phone, and an Apple Watch shows it itself. This is OAuth's authorization code
with PKCE, which almost every sign-in server has:

```csharp
var result = await SignIn.SignInWithBrowserAsync(pageClosed.Token);        // SignedIn, Denied or Cancelled
```

The server sends the user back to an address of the app, and has to know it before. Enter these for the app's client:

| Where the app runs | The address |
|---|---|
| Wear OS | `https://wear.googleapis.com/3p_auth/<application id>` |
| Apple Watch | `<bundle id of the watch app>:/signed-in` in lower case, for example `com.example.myapp.watchkitapp:/signed-in`, or your own as `AppleCallbackUrl` |
| Preview and live mode | `http://localhost:5291/signed-in` |

- ⚠️ On Wear OS, show a "Cancel" button that cancels the token while the app waits. Nothing tells the watch that the user closed the browser on the
  phone. `PhoneUnavailableException` says that no phone is near: offer the code then.
- On an Apple Watch, watchOS first asks whether the app may use the website to sign in. The user can close the page with its ✕, which is
  `Cancelled`.
- When the server has another client for this way, give it as `BrowserClientId`.
- For a server with a protocol of its own there is `IWebAuthenticator`, as in MAUI Essentials: it shows a page and returns the address where the
  sign-in ended. `GetCallbackUrl()` has the address from the table. ⚠️ Wear OS shows only pages for an authorization code with PKCE.
- The preview and live mode open the page in the computer's browser. In [an app's test](#testing-an-app) a dialog asks instead, and its "Sign in"
  returns a made-up code.

**With a code**, also without a phone near. This is the OAuth 2.0
[device authorization grant](https://www.rfc-editor.org/rfc/rfc8628), which many sign-in servers have. The watch shows a short code, and the user
confirms it in the browser of the phone or of any other device:

```csharp
request = await SignIn.RequestCodeAsync();                                 // show request.UserCode and request.Page
await Launcher.OpenOnPhoneAsync(request.PageWithCode ?? request.Page);     // behind a button
var result = await SignIn.WaitForUserAsync(request, pageClosed.Token);     // SignedIn, Denied or Expired
```

`WaitForUserAsync` asks the server every few seconds. It goes on when the user comes back to the app, and after a lost connection. A QR code of
the page is the quickest way to an iPhone.

**From the phone app**, where the user is signed in already. The phone app gets tokens for the watch and sends them with a user info, which also
reaches a closed watch app:

```csharp
// On the phone, with the plugin
var json = JsonSerializer.Serialize(new { AccessToken = "…", RefreshToken = "…", ExpiresAt = expiresAt, ClientId = "my-phone-app" });
await messaging.TransferUserInfoAsync(new Dictionary<string, object> { ["payload"] = json });

// On the watch: builder.Services.AddPhoneMessageHandler<AccountFromPhone>();
public sealed class AccountFromPhone(IOAuthSignIn signIn) : IPhoneMessageHandler
{
    public Task OnUserInfoReceivedAsync(IReadOnlyDictionary<string, string> userInfo, CancellationToken cancellationToken)
    {
        return userInfo.TryGetPayload(OAuthTokens.JsonTypeInfo, out var tokens) ? signIn.SignInAsync(tokens) : Task.CompletedTask;
    }
}
```

- 🛑 **Don't send the phone's own refresh token.** Many servers give a new one at each use and end the sign-in when an old one comes back, so two
  devices with the same token sign each other out. The phone app asks the server for a second set for the watch, as
  [WatchSignIn.cs](https://github.com/Kebechet/Watchious/blob/main/samples/Watchious.Samples.Phone/WatchSignIn.cs) of the phone sample does.
- ⚠️ Send the phone app's `ClientId` too when it isn't the watch's. The server renews tokens only for the client that got them.
- ⚠️ Send tokens with `TransferUserInfoAsync`, not with the application context, which stays on both devices.

**Then**, `(await SignIn.GetTokensAsync())?.AccessToken` is what a request to your server needs. It is null when nobody is signed in, and it
throws `HttpRequestException` when an expired token can't be renewed because there is no connection. `SignedInChanged` tells an open page about a
sign-in from the phone, and about one that the server ended.

Device > Account in the samples shows all three ways, against a public demo server.

Whoever has an Apple account, or a password or Google account saved on the watch, can also sign in [with a tap](#accounts-of-apple-and-google).

### Accounts of Apple and Google

Some users have an account that a tap is enough for: their Apple account on an Apple Watch, and a saved password, a passkey or a
Google account on Wear OS. The optional package `Kebechet.Watchious.Authentication` asks the watch for them:

```xml
<PackageReference Include="Kebechet.Watchious.Authentication" Version="$(WatchiousVersion)" />
<WatchiousEntitlement Include="SignInWithApple" />
```

```csharp
builder.Services.AddAppleSignIn();
builder.Services.AddCredentialManager(simulatedCredentials: [new PasswordCredential("sam@example.com", "secret")]);
```

`simulatedCredentials` are what the user has saved in [the preview](#preview-inspector-and-live-mode), live mode and
[tests](#testing-an-app), which ask in a dialog. A watch ignores them. For Sign in with Apple these three have a made-up
account.

```razor
@using Watchious.Authentication
@inject IAppleSignInAuthenticator AppleSignIn
@inject ICredentialManager Credentials

<AppleSignInButton OnClick="SignInWithAppleAsync" />
@if (Credentials.IsSupported)
{
    <Button Text="Sign in" OnClick="SignInWithSavedAsync" />
}

@code {
    private async Task SignInWithAppleAsync()
    {
        try
        {
            var account = await AppleSignIn.AuthenticateAsync(new AppleSignInOptions { IncludeFullNameScope = true, Nonce = nonce });
            await Server.SignInWithAppleAsync(account.IdToken, account.Name);
        }
        catch (TaskCanceledException)
        {
            // The user said no.
        }
    }

    private async Task SignInWithSavedAsync()
    {
        var answer = await Credentials.GetCredentialAsync(new GetCredentialOptions { IncludePasswords = true });
        if (answer.Credential is PasswordCredential password)
        {
            await Server.SignInAsync(password.UserName, password.Password);
            return;
        }

        // The user has nothing saved, or wants something else: go on with a code or the browser.
    }
}
```

**Sign in with Apple**, on an Apple Watch only:

- `AppleSignInButton` is Apple's own button, and nothing on Wear OS. The preview shows an ordinary one. `IsSupported` says
  whether the watch has Sign in with Apple; elsewhere `AuthenticateAsync` throws `FeatureNotSupportedException`.
- ⚠️ Apple tells the name and the e-mail address only the first time that the user signs in to the app, on any of their devices.
  Keep them.
- ⚠️ Your server has to [check the token](https://developer.apple.com/documentation/signinwithapple/verifying-a-user). The app
  itself can't tell a real one from a made-up one. The token is for the bundle id of the watch app, which isn't the iPhone
  app's. `Nonce`, a random text from your server, comes back in it, so that the server knows the token is for this
  sign-in.
- The user can end the app's access in the settings. At the start of the app ask `GetCredentialStateAsync` with the `UserId`
  that you kept, and sign the user out when it says `Revoked` or `NotFound`. `CredentialRevoked` tells it while the app runs.
- ⚠️ A real Apple Watch needs the capability Sign in with Apple on the watch app's App ID, an Apple account and a passcode. When something is
  missing, the watch itself tells the user, and the app gets an `InvalidOperationException` after that. An error shown by the app would be the
  second one.
- An app that offers the account of Google, Facebook or the like needs Sign in with Apple or another login that keeps the user's
  data as private ([App Review Guidelines, 4.8](https://developer.apple.com/app-store/review/guidelines/#login-services)).

**Saved accounts**, on Wear OS only, through Android's
[Credential Manager](https://developer.android.com/training/wearables/apps/auth-wear):

- `CredentialAnswer.Status` is `Chosen`, `Cancelled` or `NothingSaved`. ⚠️ Go on with another way to sign in after the last two. A watch
  can't save a new password or passkey, and many users have none there. A watch may then still show an empty "Choose a sign in", and its
  "Dismiss" is `Cancelled` too.
- A password (`IncludePasswords`) or a passkey (`PasskeyRequestJson`, the request from your server) belongs to a website. ⚠️ The
  website has to name the app in its `assetlinks.json`, and for passwords the app has to name the website, or the watch finds
  nothing ([Digital Asset Links](https://developer.android.com/identity/credential-manager/prerequisites#configure-digital-asset-links)):

  ```xml
  <!-- Platforms/WearOS/Resources/values/asset_statements.xml -->
  <resources>
    <string name="asset_statements" translatable="false">[{ \"include\": \"https://example.com/.well-known/assetlinks.json\" }]</string>
  </resources>
  ```

  ```csharp
  // Platforms/WearOS/MainActivity.cs, above the namespace
  [assembly: MetaData("asset_statements", Resource = "@string/asset_statements")]
  ```

- A Google account needs `GoogleServerClientId`, the id of your server's OAuth client in the Google Cloud console, and there
  also an Android client with the app's id and signature. Google recommends to ask first with `OnlyAuthorizedGoogleAccounts`,
  and without it after `NothingSaved`. Your server
  [checks the token](https://developers.google.com/identity/gsi/web/guides/verify-google-id-token).
- Call `ClearCredentialStateAsync` when the user signs out, so that `IsAutoSelectEnabled` doesn't sign them in again at once.

Device > Saved accounts in the samples shows both, without a server.

### AI

A page asks a model through `IChatClient` of Microsoft.Extensions.AI and shows the answer while it arrives. 🛑 The key of the provider stays on
a server of your own, which the app asks with the user's token. [AI in a watch app](docs/ai.md) has the recipe: the client and the server to copy, what
to do when the wrist goes down in the middle of an answer, functions of the watch for the model, and which providers' packages work with NativeAOT.
Device > Assistant in the samples shows it.

An Apple Watch with Apple Intelligence also has [Apple's own model](docs/ai.md#apples-own-model), which needs neither a key nor a server.
`IPrivateCloudCompute` of `Kebechet.Watchious.FoundationModels` gives an `IChatClient` for it. ⚠️ Apple allows it only to small developers, with an
entitlement.

### Purchases and subscriptions

Subscriptions, features to unlock and things such as coins, sold through StoreKit 2 on an Apple Watch and Google Play on Wear OS. It is in the
optional package `Kebechet.Watchious.InAppBilling`:

```xml
<PackageReference Include="Kebechet.Watchious.InAppBilling" Version="$(WatchiousVersion)" />
```

```csharp
builder.Services.AddInAppBilling(simulatedProducts:
[
    new Product
    {
        Id = "premium.monthly", Name = "Premium", Price = 4.99m, CurrencyCode = "EUR", FormattedPrice = "€4.99",
        Period = new BillingPeriod(1, BillingPeriodUnit.Month),
    },
]);
```

`simulatedProducts` are what [the preview](#preview-inspector-and-live-mode), live mode and [tests](#testing-an-app) sell, in a dialog and without
money. A watch ignores them and asks its store for the products that you made in
[App Store Connect](https://developer.apple.com/help/app-store-connect/manage-subscriptions/offer-auto-renewable-subscriptions/) and in the
[Play Console](https://support.google.com/googleplay/android-developer/answer/140504).

```razor
@page "/premium"
@using Watchious.InAppBilling
@implements IDisposable
@inject IInAppBilling Billing

@if (isPremium)
{
    <Label>You have Premium. Thank you!</Label>
}
@foreach (var product in products)
{
    <Button Text="@product.Name" SecondaryText="@product.FormattedPrice" OnClick="@(() => Billing.PurchaseAsync(product))" />
}
<Button Text="Restore purchases" OnClick="@(() => Billing.RestorePurchasesAsync())" />

@code {
    private IReadOnlyList<Product> products = [];
    private bool isPremium;

    protected override async Task OnInitializedAsync()
    {
        Billing.PurchasesChanged += OnPurchasesChanged;
        products = await Billing.GetProductsAsync(["premium.monthly", "premium"]);
        await ReadPurchasesAsync();
    }

    public void Dispose() => Billing.PurchasesChanged -= OnPurchasesChanged;

    private async Task ReadPurchasesAsync()
    {
        var purchases = await Billing.GetPurchasesAsync();
        isPremium = purchases.Any(purchase => purchase.ProductId.StartsWith("premium"));
    }

    private void OnPurchasesChanged(object? sender, EventArgs e) => _ = InvokeAsync(async () =>
    {
        await ReadPurchasesAsync();
        StateHasChanged();
    });
}
```

- **The store knows what the user owns.** Ask `GetPurchasesAsync` instead of saving it. `PurchasesChanged` tells when to ask again: after a
  purchase, after one that somebody approved later, and after a refund, which Wear OS notices when the user comes back to the app.
- `PurchaseAsync` returns `Purchased`, `Cancelled` when the user closed the store's screen, or `Pending`. ⚠️ Give the user nothing for
  `Pending`: a parent still has to approve it, or the user pays later. What went wrong is an `InAppBillingException`, whose `Error` says for
  example that the watch has no network.
- ⚠️ **What the user can buy again and again needs `ConsumeAsync`**, once the app has saved what the user got for it. Until then the user can't
  buy it again, and `GetPurchasesAsync` returns it, so nothing gets lost when the app ends in between. In App Store Connect it has to be a
  consumable. Everything else Watchious confirms to the store itself, which Google Play
  [demands within three days](https://developer.android.com/google/play/billing/integrate#process).
- **Monthly and yearly.** On an Apple Watch they are two products of one subscription group. In the Play Console they are two base plans of one
  subscription, so `GetProductsAsync` returns two products there with the same `Id` and another `PlanId`. ⚠️ With two subscriptions in the Play
  Console, give the running one as `PurchaseOptions.Replaces`. Without it the user pays for both.
- **A free trial or a lower first price** is in `Product.IntroductoryPrices` when this user can have it, and `PurchaseAsync` buys with it. On
  Wear OS it is the best of the plan's offers. ⚠️ An offer with a tag of its own in the Play Console is left out, since the tag says
  that the app decides who gets it.
- `Purchase.ExpiresAt` is there on an Apple Watch only: Google tells it to a server, not to an app. While `GetPurchasesAsync` returns the
  subscription, the user has it on both.
- **With a server of your own**, send it `Purchase.Token`, and let it ask [Apple](https://developer.apple.com/documentation/appstoreserverapi)
  or [Google](https://developer.android.com/google/play/billing/security) what the purchase is worth. `PurchaseOptions.AccountToken` connects a
  purchase with the user's account in your app.
- **To try it without paying:** a [Sandbox Apple Account](https://developer.apple.com/documentation/storekit/testing-in-app-purchases-with-sandbox)
  on the Apple Watch, and a [license tester](https://developer.android.com/google/play/billing/test) on Wear OS. An emulator without a Google account
  answers `PaymentsNotAllowed`.
- What the stores ask of an app that sells something: [shipping](docs/shipping.md#what-app-store-connect-and-the-reviewers-ask).

### Weather

An Apple Watch has WeatherKit and Wear OS has nothing, so Watchious has no weather API of its own. A weather service on the web works on both
watches. [The weather in a watch app](docs/weather.md) has the recipe: the service and the page to copy, which use a rough position, ask at most
every half hour and say what is wrong without a connection, and what three services want in return. Device > Weather in the samples shows it.

### Files in the app

Everything in the app project's `Resources/Raw` folder goes into the app, as MAUI's `MauiAsset` does: a list to start with, a sound, a small
model. The app reads it by its path in that folder, on both watches and in the preview:

```csharp
await using var file = await FileSystem.OpenAppPackageFileAsync("plans/week.json");
var plan = await JsonSerializer.DeserializeAsync(file, PlanJsonContext.Default.Plan);
```

- `AppPackageFileExistsAsync` tells whether the app has a file. A missing one throws `FileNotFoundException`. ⚠️ Upper and lower case count,
  also in the preview on Windows.
- ⚠️ On Wear OS the stream only goes forward and doesn't know its length. Copy it to a `MemoryStream`, or to a file in `AppDataDirectory`,
  for code that needs more.
- `<WatchiousAsset Include="../Shared/week.json" LogicalName="plans/week.json" />` in the project takes a file from another folder.

A notification channel can have a sound of the app's own on Wear OS. Android plays only a resource, so the project names the file:
`<WatchiousNotificationSound Include="Resources/Sounds/chime.wav" />`, and the channel its name:
`new NotificationChannel("rest", "Rest") { Sound = "chime" }`. ⚠️ Android keeps a channel's sound from the app's first start with it.
An Apple Watch always plays its own sound: watchOS has no way to choose one.

### A database

For more than settings and a few files, take SQLite with
[`Microsoft.Data.Sqlite`](https://learn.microsoft.com/dotnet/standard/data/sqlite/). It works on both watches and in the preview, with
nothing else to set up:

```xml
<PackageReference Include="Microsoft.Data.Sqlite" Version="11.0.1" />
```

```csharp
await using var connection = new SqliteConnection($"Data Source={Path.Combine(FileSystem.AppDataDirectory, "workouts.db")}");
await connection.OpenAsync();
await using var command = connection.CreateCommand();
command.CommandText = "select name from workouts where distance > $distance";
command.Parameters.AddWithValue("$distance", 5);
```

- ⚠️ **Take version 11 in a .NET 10 app, too.** Version 10 brings an older SQLite with a
  [known vulnerability](https://github.com/advisories/GHSA-2m69-gcr7-jv3q), which NuGet warns about (`NU1903`).
- The package brings SQLite itself, so every watch has the same version of it.
- `sqlite-net-pcl` works on both watches, too, on an Apple Watch with the SQLite of watchOS. But its `Insert` and `Update` find the
  columns by reflection, which the build warns about ([`IL2026`](#c-that-fails-only-on-an-apple-watch)).

### Data on a new watch

**Wear OS** backs up an app's preferences and files to the user's Google account once a day, [from Wear OS 4
on](https://developer.android.com/training/wearables/data/cloud-backup-restore), and gives them to the app on the user's next
watch. So `IPreferences`, databases and files are there at its first start, and the notifications that the app has scheduled are
set again then. ⚠️ All of it may have 25 MB at most, else nothing is backed up. `IFileSystem.CacheDirectory` never is.

Watchious leaves out what is only true on the old watch, so there the app starts as on a first day:

- `ISecureStorage`: its key never leaves the watch. After a restore every value is missing, so the user signs in again.
- The permissions that the user refused, as the new watch hasn't asked yet.
- The workout that is running.

An app with other wishes names its own rules in `Platforms/WearOS/AndroidManifest.xml` ([how to write
them](https://developer.android.com/identity/data/autobackup#IncludingFiles)), and Watchious's don't apply then. They should
leave out the same files:

```xml
<!-- Platforms/WearOS/Resources/xml/my_rules.xml, for <application android:dataExtractionRules="@xml/my_rules"> -->
<data-extraction-rules>
  <cloud-backup>
    <exclude domain="sharedpref" path="watchious_secure.xml" />
    <exclude domain="sharedpref" path="watchious_refused_permissions.xml" />
    <exclude domain="file" path="Watchious/workout.json" />
    <!-- … and what the app doesn't want to have there -->
  </cloud-backup>
</data-extraction-rules>
```

With `android:allowBackup="false"` nothing is backed up.

**An Apple Watch** is backed up to its iPhone. Apple [names the settings](https://support.apple.com/en-us/108358) of other
companies' apps as a part of that, and not their files. ⚠️ What a Watchious app finds on a new Apple Watch wasn't tried yet, so
don't rely on any of it.

**The same data on every device** needs a server. The usual way is your app's own backend: the watch writes a change to its
[database](#a-database) at once, and [work in the background](#watch-apis) sends what is still waiting with `HttpClient` when
there is a connection. Apple's `NSUbiquitousKeyValueStore` and CloudKit reach the user's Apple devices only, and neither was
tried from C#. Android has nothing like them of its own.

### Location

```csharp
try
{
    await Geolocation.StartListeningForegroundAsync(new GeolocationListeningRequest
    {
        DesiredAccuracy = GeolocationAccuracy.High,
        MinimumTime = TimeSpan.FromSeconds(5),
        MaximumDelay = TimeSpan.FromMinutes(1),
    });
}
catch (FeatureNotEnabledException)
{
    text = "Turn the watch's location on";
}
```

- `HasGps` says whether the watch has a GPS of its own. ⚠️ Without one, a Wear OS watch knows its position only near its phone or near a
  known Wi-Fi, so a running app tells its user to take the phone along.
- `ListeningFailed` with `PositionUnavailable` means that there is no position at the moment: the watch lost its phone, or is indoors.
  Wear OS doesn't tell, so Watchious says it when none has come for a minute (for three times `MinimumTime` when that is longer).
  The listening goes on, and `LocationChanged` comes again with the next position.
- With `MaximumDelay` a Wear OS watch may sleep and hand over several positions at once, when it is at least twice `MinimumTime`. They also
  come when the screen comes back on. An Apple Watch and Wear OS 3 give each position at once.
- For a workout use [`Kebechet.Watchious.Health`](src/Watchious.Health/README.md), which records the route with the screen off too.

**With the wrist down.** An app gets positions while it is on the screen. To record a walk or to lead the user somewhere they have to go
on, which the project allows and the request asks for:

```xml
<WatchiousBackgroundLocation>true</WatchiousBackgroundLocation>
```

```csharp
await Geolocation.StartListeningForegroundAsync(new GeolocationListeningRequest
{
    DesiredAccuracy = GeolocationAccuracy.Best,
    Background = new BackgroundListening { Text = "On a walk", Route = Routes.Walk() },
});
```

- The listening starts while the app is on the screen, and goes on until `StopListeningForeground()`, also behind the watch face and
  other apps. The user allows the location while the app is used, and nothing more: it needs no `LocationAlways`.
- On Wear OS the watch face and the notifications show meanwhile that the app is running, with the `Text`. A tap opens the app at the
  `Route`. Without the permission for notifications, which Watchious asks for here, the listening goes on unseen.
- The page may be closed by then, so a service of the app keeps the positions, as `WalkRecorder.cs` in the Counter sample does.
- ⚠️ The GPS takes a lot of the battery: stop as soon as the user has arrived, and choose a longer `MinimumTime` where a position each
  second isn't needed.
- Without the property the build warns with `WATCHIOUS013`, and the call throws a `FeatureNotSupportedException` that names it.
- [The preview](#preview-inspector-and-live-mode) never lowers the wrist, so the positions go on there anyway. In live mode they
  come only while the app is on the watch's screen.

### Places

The address of a position, the position of an address, and the watch's own map app: MAUI's `IGeocoding` and `IMap`. They are in
the optional package `Kebechet.Watchious.Maps`, since it loads MapKit into the app on an Apple Watch:

```xml
<PackageReference Include="Kebechet.Watchious.Maps" Version="$(WatchiousVersion)" />
```

```csharp
builder.Services.AddMaps();
```

```razor
@using Watchious.Maps
@inject IGeocoding Geocoding
@inject IMap Map

<Button Text="Walk to the station" OnClick="WalkAsync" />

@code {
    private async Task WalkAsync()
    {
        var stations = await Geocoding.GetLocationsAsync("Hauptbahnhof, Berlin");
        if (stations.Count > 0)
        {
            await Map.TryOpenAsync(stations[0], new MapLaunchOptions { Name = "Station", NavigationMode = NavigationMode.Walking });
        }
    }
}
```

- `GetPlacemarksAsync` tells the address of a position, such as one of `IGeolocation`, in parts: `Thoroughfare` is the street,
  `SubThoroughfare` the number and `Locality` the town. `FeatureName` is the name of the place; on Wear OS it is
  often only the number of the house.
- Both ask Apple or Google over the network, and throw an `IOException` when no answer comes, such as without a connection. They
  need no permission. Ask when the user wants to know, and not for each position on a walk: Apple limits how often one app may
  ask.
- `TryOpenAsync` opens Apple Maps on an Apple Watch. On Wear OS it opens the map app that the user has, and returns false
  without one. The phone has one more likely: `ILauncher.OpenOnPhoneAsync` opens
  `https://www.google.com/maps/search/?api=1&query=52.525,13.369` there.
- Every app has `Location.CalculateDistance`, the distance to another position as the crow flies, without the package.
- In [the preview](#preview-inspector-and-live-mode) and in live mode the places are made up, near the user and always the same,
  and the map is a line in the log.

### Heights and steps

```razor
@implements IDisposable
@inject IAltimeter Altimeter

<Label>@height.ToString("F1") m</Label>
<Button Text="Start" OnClick="Altimeter.StartAsync" IsEnabled="!Altimeter.IsMonitoring" />

@code {
    private double height;

    protected override void OnInitialized() => Altimeter.ReadingChanged += OnReadingChanged;

    public void Dispose()
    {
        Altimeter.ReadingChanged -= OnReadingChanged;
        Altimeter.Stop();
    }

    private void OnReadingChanged(object? sender, AltimeterChangedEventArgs e)
    {
        height = e.Reading.RelativeAltitude;
        _ = InvokeAsync(StateHasChanged);
    }
}
```

- `IAltimeter` measures how far the watch has gone up or down since `StartAsync`, from the air pressure. The weather changes that too, so it
  suits a flight of stairs or a climb better than a whole day.
- `Altitude` is the height above sea level, with its `Accuracy`. Only an Apple Watch knows it, and not at once: both are `null` until then, and
  always on Wear OS, where `IGeolocation` tells the height with the position (`Location.Altitude`).
- `IPedometer` counts the steps since its start. An Apple Watch also tells the distance, the floors up and down, the steps per minute and the
  speed with its pace. `Metrics` says which of them the watch has: only `Steps` on Wear OS. There a workout tells more
  ([`Kebechet.Watchious.Health`](src/Watchious.Health/README.md)), and so do
  [today's totals](src/Watchious.Health/README.md#what-the-user-did-today).
- `IDeviceMotion` takes apart what `IAccelerometer` adds up: gravity, which says how the watch is held, and what the user's arm does.
- The usage description is `Motion` ([Permissions and capabilities](#permissions-and-capabilities)). An app for Wear OS with `IAltimeter` and
  no `IPedometer` doesn't need it.

### What the user is doing

Whether the user stands still, walks, runs, cycles or is in a vehicle, for example to offer a workout or to remember where the
car was parked. It is in the optional package `Kebechet.Watchious.ActivityRecognition`, since it brings a part of Google Play
services on Wear OS:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.ActivityRecognition" Version="$(WatchiousVersion)" />
  <WatchiousUsageDescription Include="Motion" Text="Shows whether you walk or run." />
</ItemGroup>
```

```csharp
builder.Services.AddActivityRecognition();
```

```razor
@using Watchious.ActivityRecognition
@implements IDisposable
@inject IActivityRecognition Activities

<Label>@activity?.Activity</Label>
<Button Text="Start" OnClick="Activities.StartAsync" IsEnabled="!Activities.IsMonitoring" />

@code {
    private RecognizedActivity? activity;

    protected override void OnInitialized() => Activities.ActivityChanged += OnActivity;

    public void Dispose()
    {
        Activities.ActivityChanged -= OnActivity;
        Activities.Stop();
    }

    private void OnActivity(object? sender, RecognizedActivity e)
    {
        activity = e;
        _ = InvokeAsync(StateHasChanged);
    }
}
```

- `Activity` is `Still`, `Walking`, `Running`, `Cycling`, `InVehicle`, or `Unknown` when the watch can't tell. `Confidence` says
  how sure it is, and `Since` when it noticed.
- The watch needs some time until it is sure of something new, so it suits no page that has to react at once. For a workout that
  the user starts, take [`Kebechet.Watchious.Health`](src/Watchious.Health/README.md).
- An Apple Watch tells nothing while it has suspended the app, and tells the activity of then when the app goes on. On Wear OS
  it goes on until `Stop`, and costs battery.
- In [the preview](#preview-inspector-and-live-mode) and in live mode, `Speed` on the page decides.

### Bluetooth devices

A heart rate strap, a power meter, a light or a sensor of your own, if it speaks Bluetooth LE. The watch finds it and connects to it itself,
without the phone. It is in the optional package `Kebechet.Watchious.Bluetooth`:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.Bluetooth" Version="$(WatchiousVersion)" />
  <WatchiousUsageDescription Include="Bluetooth" Text="Reads your heart rate strap." />
</ItemGroup>
```

```csharp
builder.Services.AddBluetooth();
```

```razor
@using Watchious.Bluetooth
@implements IDisposable
@inject IBluetooth Bluetooth

<Label Style="TextStyle.Title">@(heartRate?.ToString() ?? "-")</Label>
<Button Text="Connect" OnClick="@(() => Bluetooth.StartScanAsync([HeartRateStrap.Service]))" IsEnabled="!Bluetooth.IsScanning && device is null" />

@code {
    private IBluetoothDevice? device;
    private HeartRateStrap? strap;
    private int? heartRate;

    protected override void OnInitialized() => Bluetooth.DeviceFound += OnFound;

    public void Dispose()
    {
        Bluetooth.DeviceFound -= OnFound;
        Bluetooth.StopScan();
        if (strap is not null)
        {
            strap.HeartRateChanged -= OnHeartRate;
            strap.Dispose();
        }

        device?.Dispose();
    }

    private void OnFound(object? sender, FoundBluetoothDevice found)
    {
        Bluetooth.StopScan();
        _ = InvokeAsync(() => ConnectAsync(found.Id));
    }

    private async Task ConnectAsync(string id)
    {
        device = await Bluetooth.ConnectAsync(id);
        strap = new HeartRateStrap(device);
        strap.HeartRateChanged += OnHeartRate;
        await strap.StartAsync();
    }

    private void OnHeartRate(object? sender, HeartRateMeasurement e)
    {
        heartRate = e.BeatsPerMinute;
        _ = InvokeAsync(StateHasChanged);
    }
}
```

`HeartRateStrap` reads Bluetooth's standard Heart Rate Service, which straps of all makers have, also the times between the beats. For any other
device the app reads, writes and subscribes to its characteristics itself, by their ids. `BluetoothUuid.Create` makes one of a
standard's number:

```csharp
var battery = await device.ReadAsync(BluetoothUuid.Create(0x180F), BluetoothUuid.Create(0x2A19)); // one byte, in percent
```

- `ConnectAsync` waits until the device is near, for as long as its `CancellationToken` lets it. The app can keep the `Id` and connect with it
  the next time without a search. ⚠️ The same device has another `Id` on each watch.
- `Disconnected` tells that the device went out of reach or was turned off. `ConnectAsync` with the same `Id` waits for it to come back, as
  the sample's Device > Strap does.
- Most straps send only while they are worn. ⚠️ A device that is connected to a phone already can often not be found.
- `StartScanAsync` without a service finds every device nearby. Android looks for those only while the screen is on.
- ⚠️ An Apple Watch lets each app connect to two devices at the same time, and its simulator has no Bluetooth: `IsSupported` is false there.
- ⚠️ With the wrist down an Apple Watch suspends the app, and Wear OS may end it. During [a workout](src/Watchious.Health/README.md) and in an
  `IRuntimeSession` it runs on.
- On Wear OS 3 the user is asked for the location too, as Android looks for Bluetooth devices only then. The declaration `Bluetooth` brings that
  permission for Wear OS 3 alone. On newer watches the app tells Android that it doesn't look for the user's place, so Android leaves out
  beacons ([for an app that wants them](src/Watchious.Sdk/README.md#permissions-and-capabilities)).
- In [the preview](#preview-inspector-and-live-mode) and in live mode there is one strap, which sends the page's `Heart rate`. `Heart rate
  strap near` takes it away.

### Speech

`ITextToSpeech` reads a text aloud, such as the next exercise while the user's eyes are elsewhere:

```csharp
await TextToSpeech.SpeakAsync("Turn left", new SpeechOptions { Rate = 1.2f });
```

- `SpeakAsync` returns after the last word, so a sound or the next step can follow it. Cancelling stops the speech.
- `SpeechOptions` has MAUI's `Pitch` (0 to 2), `Volume` (0 to 1), `Rate` (0.1 to 2) and `Locale`. A value outside of its range throws
  `ArgumentOutOfRangeException`. A `Rate` of 1 is the voice's own speed and 2 twice as fast; an Apple Watch doesn't get slower than about 0.6.
  Without a `Rate` and a `Pitch`, a Wear OS watch takes the ones of its settings.
- Music and podcasts get quieter meanwhile, those of other apps and [the app's own](#music-and-podcasts). `OtherAudio = OtherAudio.Pauses`
  pauses them, for a longer text, and `OtherAudio.KeepsPlaying` leaves them as they are. A Wear OS watch does that only for an app that is on
  the screen or has a foreground service, such as a workout's.
- A Wear OS watch may need seconds for its first words after a restart. Its voice gets ready as soon as a page injects `ITextToSpeech`, so
  inject it on a page that comes before the one that speaks. A watch without a voice throws `FeatureNotSupportedException`.
- [The preview](#preview-inspector-and-live-mode) and live mode say nothing, and write the text to the output.

`ISpeechToText` works the other way round. It opens the watch's own screen for voice input, and returns what the user said:

```csharp
var question = await SpeechToText.ListenAsync("Your question");
if (question is not null)
{
    await AskAsync(question);
}
```

- It needs no permission, because the watch listens and not the app. The user can also type there.
- It returns `null` when the user goes back without a text. Cancelling closes the screen. A second question waits for the first one's answer.
- On Wear OS `culture` is the language that the user speaks, else it is the watch's. The first parameter says what to say, but Google's screen
  doesn't show it on every watch, so say it on the page too.
- An Apple Watch chooses the language itself. It may open its handwriting or its keyboard first, with a button for dictation. With
  `suggestions`, such as "Yes" and "On my way", it shows a button for dictation and those answers below it. Wear OS leaves them out.
- A Wear OS watch without voice input throws `FeatureNotSupportedException`. For a text that the user corrects afterwards, take a
  [`TextField`](#text-input).
- In the preview, in live mode and in [an app's tests](#testing-an-app) a prompt asks for the text.

### Sounds and recording

A timer's beep, a coach's recorded words, or a voice memo, in the shape of
[Plugin.Maui.Audio](https://github.com/jfversluis/Plugin.Maui.Audio). It is in the optional package `Kebechet.Watchious.Audio`. Only an app that
records says why:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.Audio" Version="$(WatchiousVersion)" />
  <WatchiousUsageDescription Include="Microphone" Text="Records your voice memos." />
</ItemGroup>
```

```csharp
builder.Services.AddAudio();
```

A sound of the app is a file in the app project's [`Resources/Raw`](#files-in-the-app) folder:

```razor
@using Watchious.Audio
@implements IDisposable
@inject IAudioManager Audio
@inject IFileSystem FileSystem

<Button Text="Start" OnClick="StartAsync" />

@code {
    private IAudioPlayer? beep;

    public void Dispose() => beep?.Dispose();

    private async Task StartAsync()
    {
        if (beep is null)
        {
            await using var file = await FileSystem.OpenAppPackageFileAsync("beep.wav");
            beep = Audio.CreatePlayer(file);
        }

        await Task.Delay(TimeSpan.FromSeconds(30));
        beep.Play();
    }
}
```

- Both watches play WAV, MP3 and AAC (`.m4a`). `CreatePlayer` keeps the sound in memory; `CreatePlayerFromFileAsync` plays a longer one from
  a file on the watch.
- `PlayAsync` waits for the sound's end, for one after the other or for words after a sound. `PlaybackEnded` tells it too. `Loop`, `Volume`,
  `Balance`, and `Speed` from 0.5 to 2 can change while it plays.
- Music of another app keeps playing. `new AudioPlayerOptions { OtherAudio = OtherAudio.GetsQuieter }` turns it down meanwhile, and
  `OtherAudio.Pauses` pauses it.
- ⚠️ With the wrist down a watch may suspend the app, and its sound with it. During [a workout](src/Watchious.Health/README.md) and in an
  `IRuntimeSession` it plays on.
- For songs and episodes that go on with the screen off there are [Music and podcasts](#music-and-podcasts).

**Recording.** The first start asks for the microphone:

```csharp
private IAudioRecorder? recorder;

private async Task RecordAsync()
{
    recorder ??= Audio.CreateRecorder();
    try
    {
        await recorder.StartAsync();
    }
    catch (Exception exception) when (exception is PermissionException or FailedToStartRecordingException)
    {
        text = exception.Message;
    }
}

private async Task StopAsync()
{
    var memo = await recorder!.StopAsync();
    File.Move(memo.GetFilePath(), Path.Combine(FileSystem.AppDataDirectory, "memo.m4a"), overwrite: true);
}
```

- It writes AAC, 480 KB a minute, which `AudioRecorderOptions.SampleRate` and `BitRate` change. The file is in the cache directory, which the
  watch may empty, unless `StartAsync` gets the path of another one.
- Other apps' audio pauses meanwhile, and an Apple Watch plays no haptics.
- `Interrupted` tells that the watch ended the recording, as for a call. `StopAsync` gives what was recorded until then.
- `CanRecordAudio` is false on a watch without a microphone.

**With the wrist down.** A recording ends when the app leaves the screen. One that goes on needs the project's leave, and asks for it:

```xml
<WatchiousBackgroundRecording>true</WatchiousBackgroundRecording>
```

```csharp
recorder = Audio.CreateRecorder(new AudioRecorderOptions
{
    Background = new BackgroundRecording { Text = "Recording a memo", Route = Routes.Memo() },
});
```

- It starts while the app is on the screen, and goes on until `StopAsync`, also behind the watch face and other apps.
- On Wear OS the watch face and the notifications show meanwhile that the app is running, with the `Text`. A tap opens the app at the
  `Route`. Without the permission for notifications, which Watchious asks for here, the recording goes on unseen.
- Without the property the build warns with `WATCHIOUS013`, and `StartAsync` throws a `FeatureNotSupportedException` that names it.
- [The preview](#preview-inspector-and-live-mode) and live mode make no sound and have no microphone: a sound takes its time and is written to
  the output, and a recording is silent, and as long as it took.

### Music and podcasts

Songs and episodes that play to headphones with the screen off, one after the other, while the watch's media controls and the buttons of the
headphones turn them too. It is in the optional package `Kebechet.Watchious.Media`, which brings the background mode and the permissions that
this needs:

```xml
<PackageReference Include="Kebechet.Watchious.Media" Version="$(WatchiousVersion)" />
```

```csharp
builder.Services.AddMediaPlayer();
```

The app has one player, `IMediaPlayer`, with the names of MAUI's `MediaElement` and a queue. It goes on when its page is left, so a page only
shows it:

```razor
@page "/podcast"
@using Watchious.Media
@implements IDisposable
@inject IMediaPlayer Media

<Label Style="TextStyle.Title">@Media.CurrentItem?.Title</Label>
<Label>@Media.Position.ToString(@"m\:ss")</Label>
@if (Media.CurrentState is MediaPlayerState.Playing)
{
    <Button Text="Pause" OnClick="Media.Pause" />
}
else
{
    <Button Text="Play" OnClick="Media.Play" />
}

@code {
    protected override void OnInitialized()
    {
        if (Media.Queue.Count == 0)
        {
            Media.SetQueue([
                new MediaItem(MediaSource.FromUri("https://example.com/12.mp3")) { Title = "The long run", Artist = "Run talk" },
                new MediaItem(MediaSource.FromUri("https://example.com/13.mp3")) { Title = "Shoes", Artist = "Run talk" },
            ]);
            Media.SkipInterval = TimeSpan.FromSeconds(30);
        }

        Media.StateChanged += OnChanged;
        Media.CurrentItemChanged += OnChanged;
        Media.PositionChanged += OnChanged;
    }

    public void Dispose()
    {
        Media.StateChanged -= OnChanged;
        Media.CurrentItemChanged -= OnChanged;
        Media.PositionChanged -= OnChanged;
    }

    private void OnChanged(object? sender, EventArgs e) => _ = InvokeAsync(StateHasChanged);
}
```

- ⚠️ Call `Play` while the app is on the screen. Without headphones the watch then asks for them, and a newer Wear OS watch also offers its own
  speaker. When the user chooses none, `CurrentState` is `Paused` again. The same goes for a pause by headphones, by a call, or by another app that
  plays: show what `CurrentState` says, not what the app asked for.
- `MediaSource.FromUri` plays a file or a stream (HLS) from the network, `FromFile` one that the app
  [downloaded](#downloads), and `FromResource` one from [`Resources/Raw`](#files-in-the-app). Both watches play MP3, AAC (`.m4a`) and
  WAV. ⚠️ A stream takes much more of the battery than a file on the watch, and ends where there is no network. `MediaFailed` tells that, and
  `Play` tries it again.
- `SkipInterval` is for podcasts: headphones and media controls then go so far on and back. Without it they go to the next and the previous
  item.
- `Speed` from 0.5 to 2 keeps the pitch. `ShouldLoopPlayback` begins the queue again after its last item.
- `MediaItem.Artwork` is the picture beside the title in the watch's media controls.
- `<Apple.NowPlayingView />` shows the Apple Watch's own media controls in the app, with the volume on the crown. It has to be all there is on
  its page or its `Tab`, which it fills. The watch decides what it shows: what plays now or played last, also from another app or from the
  iPhone. ⚠️ A Wear OS watch shows an empty page there, so open the page only where `IDeviceInfo.Platform` is `WatchPlatform.watchOS`. The
  preview shows a sketch.
- `PositionChanged` comes each second, only while it plays. The position isn't kept when the app ends: save `Position`, and give it to
  `SetQueue` as `startPosition`.
- A sound of [`IAudioManager`](#sounds-and-recording) mixes with this music, turns it down or pauses it, as its `OtherAudio` says. So do
  [spoken words](#speech), which turn it down unless they say something else. A recording pauses it.
- ⚠️ Google Play asks why the app has a foreground service for media ([shipping](docs/shipping.md#google-play)), and Apple allows
  the background mode `audio` only [for playing](https://developer.apple.com/app-store/review/guidelines/#software-requirements).
- [The preview](#preview-inspector-and-live-mode) and live mode make no sound and load nothing: each item takes three minutes, and the output
  says what plays.

### Extra buttons

Some Wear OS watches have up to three buttons beside the power and the back button. An app on the screen can use them where a tap is hard,
such as for a lap in a run or for the end of a timer:

```razor
@implements IDisposable
@inject IHardwareButtons HardwareButtons

<Button Text="Lap" OnClick="AddLap" />

@code {
    protected override void OnInitialized() => HardwareButtons.ButtonPressed += OnButtonPressed;

    public void Dispose() => HardwareButtons.ButtonPressed -= OnButtonPressed;

    private void OnButtonPressed(object? sender, HardwareButtonPressedEventArgs e)
    {
        e.IsHandled = true;
        _ = InvokeAsync(() =>
        {
            AddLap();
            StateHasChanged();
        });
    }
}
```

- `IsHandled` keeps the press in the app, so set it before the first `await`. A press that no handler uses goes on to Android.
- `HardwareButtons.Buttons` has the buttons that the watch has, each with its place in the user's language, such as "Top right", and its
  distance from the screen's corner, for a hint beside it.
- ⚠️ Many watches have no extra button, and an Apple Watch never tells an app of its buttons this way. Whatever one does needs a control on the
  screen, too.
- A press comes once, also when the user holds the button, and also while a dialog is open. The power and the back button stay the watch's.

The preview draws the buttons on its Wear OS watch, to click. An emulator has none, but presses them with
`adb shell input keyevent KEYCODE_STEM_1`.

### Asking for a permission

`IPermissions` is MAUI Essentials' `Permissions` as a service. A page explains why it asks, asks when it needs the answer, and
helps a user who said no:

```razor
@inject IPermissions Permissions
@inject IDialogService Dialogs

<Button Text="Show the way" OnClick="ShowWayAsync" />

@code {
    private async Task ShowWayAsync()
    {
        if (Permissions.ShouldShowRationale<Permissions.LocationWhenInUse>())
        {
            await Dialogs.DisplayAlertAsync("Location", "The way home starts where you are.", "OK");
        }

        var status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
        if (status is not (PermissionStatus.Granted or PermissionStatus.Limited))
        {
            await Dialogs.DisplayAlertAsync("Location", "Allow it in the watch's settings to see the way.", "OK");
            return;
        }

        // ...
    }
}
```

| Permission | Declared as | |
|---|---|---|
| `LocationWhenInUse` | `Location` | what `IGeolocation` asks for |
| `LocationAlways` | `Location` and `LocationAlways` | the user is asked for the first, and then for this one |
| `PostNotifications` | nothing | what `ILocalNotifications` asks for. Before Wear OS 4 there is no question, and the status tells whether the user turned the app's notifications off |
| `Motion` | `Motion` | what `IPedometer` and `IActivityRecognition` ask for, and `IAltimeter` on an Apple Watch |
| `Microphone` | `Microphone` | what [`IAudioRecorder`](#sounds-and-recording) asks for |
| `Bluetooth` | `Bluetooth` | what `IBluetooth` asks for. Before Android 12 the app has it without asking, and `IBluetooth` asks for `LocationWhenInUse` there |
| your own class, derived from `Permissions.AndroidPermission` | the app's `AndroidManifest.xml` | Android's permissions by name, such as `android.permission.CAMERA`. An Apple Watch reports `Granted` |

| `PermissionStatus` | |
|---|---|
| `Unknown` | the app hasn't asked, or the user closed the question without an answer |
| `Granted` | |
| `Limited` | with less than the app asked for: ⚠️ only the approximate location (MAUI says `Restricted` for it on Android), or on watchOS notifications that come without a sound |
| `Denied` | the user refused |
| `Disabled` | the user turned the watch's location off. Nothing is asked then |
| `Restricted` | watchOS only: the user can't allow it, for example because of Screen Time |

- `CheckStatusAsync` never asks. A permission that the app's project doesn't declare throws `PermissionException`, which says
  what to add, and the build warns about it (`WATCHIOUS013`).
- An Apple Watch asks once. Wear OS stops asking after the second refusal, and `ShouldShowRationale` is true between the two.
- After that only the watch's settings help. `IAppInfo.ShowSettingsUI()` opens the app's page there on Wear OS. ⚠️ No app can open
  the settings of an Apple Watch: say where they are, Privacy & Security for all of these but the notifications.
- `RequestAsync` needs the app on the screen.
- The [preview](#preview-inspector-and-live-mode) asks nobody: "Permissions" beside its watch is the user's answer to each question, as
  `?permissions=Denied` in the address is.
- ⚠️ Google Play wants a [declaration](docs/shipping.md) from an app with `LocationAlways`, and Watchious itself uses the location
  only while the app is on the screen, records a workout's route or [goes on with the wrist down](#location), which need no
  `LocationAlways`.

## Localization

Texts are .NET's: a resx file for each language and `IStringLocalizer<T>`, which every app has without registering it. The
template starts with both.

| File | |
| --- | --- |
| `Resources/Strings.resx` | The texts in the app's own language, `<NeutralLanguage>en</NeutralLanguage>` in the project |
| `Resources/Strings.sk.resx` | Their Slovak translation. A text that isn't in it comes in the app's own language |
| `Resources/Strings.cs` | `public sealed class Strings;`, which names the files |

```razor
@inject IStringLocalizer<Strings> Texts

<Label>@Texts["Hello"]</Label>
<Label>@Texts["Count", count]</Label>
```

**What the watch itself shows,** the app's name in the list of apps and the texts of its permission questions, is in the project:

```xml
<PropertyGroup>
  <ApplicationTitle>Watchious Counter</ApplicationTitle>
</PropertyGroup>
<ItemGroup>
  <WatchiousApplicationTitle Include="Počítadlo Watchious" Language="sk" />
  <WatchiousUsageDescription Include="Location" Text="Shows where you are." />
  <WatchiousUsageDescription Include="Location" Language="sk" Text="Ukazuje, kde si." />
</ItemGroup>
```

The build finds the app's languages in these items and the resx files, and tells both watches, so that what they add to the app,
such as the back button's name for VoiceOver, is in the same language. The names of notification channels and actions take their
texts from the app's services:

```csharp
builder.ConfigureNotifications((notifications, services) =>
{
    var texts = services.GetRequiredService<IStringLocalizer<Strings>>();
    notifications.AddChannel(new NotificationChannel("reminders", texts["Reminders"]));
});
```

- **The watch's language is the phone's.** An Apple Watch can have
  [one of its own](https://support.apple.com/guide/watch/change-the-language-and-orientation-apd0bf18f46b/watchos) in the iPhone's
  Watch app. The app comes in the first of the user's languages that it has: for German, then Slovak, an app in English and Slovak is
  in Slovak. `CultureInfo.CurrentUICulture` is that language, and `CurrentCulture` its formats.
- **When the user changes it,** the app on an Apple Watch has the new language from its next start. On Wear OS the app runs on: it
  creates its pages again in the new language, with the same navigation stack, and renames its notification channels. Keep a text's
  key in a service, not the text.
- ⚠️ **Dates, numbers and sorting come from the watch,** so they differ in details: the same Slovak date is "piatok 25. decembra
  2026" on Wear OS and "piatok, 25. decembra 2026" on an Apple Watch. .NET uses its ICU library on Wear OS and Apple's own functions
  on watchOS ([hybrid globalization](https://github.com/dotnet/runtime/blob/main/docs/design/features/globalization-hybrid-mode.md)),
  where the overloads of `CompareInfo.IsPrefix` and `IsSuffix` that return a `matchLength` throw. For text that a program reads, use
  `CultureInfo.InvariantCulture`.
- **In the preview,** the list next to the watch's changes the language, as `?language=sk` in the address does. Live mode uses the watch's.
- Texts that aren't in the project's resx files or those of a project it references, such as a package's, need the list of
  languages: `<WatchiousLanguages>sk;cs</WatchiousLanguages>`.

**Watchious's own texts** are in English. With `builder.UseWatchiousTexts<Strings>()` they come from the app's resx files, under these
names. One that isn't there stays in English.

| Name | English | |
| --- | --- | --- |
| `Watchious.Error` | Something went wrong | [Instead of a page that throws](#errors), and over the app |
| `Watchious.Back`, `Watchious.Retry` | Back, Retry | The buttons under it on a page. VoiceOver also says Back for the back button of a page that is [asked](#keeping-the-user-on-a-page) |
| `Watchious.Dismiss` | Dismiss | The button under it over the app, on watchOS |
| `Watchious.OK`, `Watchious.Cancel` | OK, Cancel | The buttons of `DisplayPromptAsync` without texts of their own |
| `Watchious.StopAlarm` | Stop | The button that ends a ringing alarm on Wear OS |
| `Watchious.WorkoutInProgress` | Workout in progress | The notification of a running workout on Wear OS |
| `Watchious.Notifications`, `Watchious.Workout`, `Watchious.Session`, `Watchious.Alarm`, `Watchious.Location`, `Watchious.Recording` | Notifications, Workout, Session, Alarm, Location, Recording | The channels that Watchious makes itself, in the settings of a Wear OS watch: for notifications without a channel, for workouts, for a [runtime session](src/Watchious.Sdk/README.md#runtime-sessions-and-alarms), for the [location with the wrist down](#location), and for [such a recording](#sounds-and-recording) |

The Counter sample is in English, Slovak and Arabic: its first page, its Language page and its notifications.

### Right-to-left layout

In Arabic, Hebrew and the other languages that are read from right to left, both watches turn the whole layout around: rows start at
the right, `Start` is the right side, chevrons, sliders and bars point the other way. The app does nothing for it. MAUI's
`FlowDirection` changes it for the whole app in its theme, or for one page:

```csharp
builder.ConfigureTheme(theme => theme.FlowDirection = FlowDirection.LeftToRight);
```

```csharp
@code {
    // A game board, on which a swipe to the right moves to the right in every language.
    protected override void OnInitialized()
    {
        FlowDirection = FlowDirection.LeftToRight;
    }
}
```

`MatchParent`, the default, is the theme's direction for a page, and the watch's for the theme.

- **What turns around:** `Left` and `Right` of a `Thickness`, which are the start and the end, the points of a gradient, tabs
  that turn sideways, a `Slide` transition, and the icons that show a direction, such as `Run` and `List`. An `Image` with a `Source`
  doesn't. `ChevronLeft` and `ChevronRight` stay as they are; `ChevronBackward` and `ChevronForward` turn around.
- **What doesn't:** each text runs as its first letter does, so "5.2 km" stays "5.2 km" in an Arabic app. `OnSwiped` tells where the
  finger really moved. Wear OS goes back on a swipe to the right in every language; on an Apple Watch the swipe starts at the right edge.
- ⚠️ **Which apps the watch turns around:** Wear OS every app, also one without a translation in the user's language. watchOS only one
  that has the language. An app that isn't made for it sets its theme's `FlowDirection` to `LeftToRight`.
- ⚠️ On an Apple Watch the clock, the page's title, the toolbar and the back button don't follow a page's own `FlowDirection`, and the
  clock doesn't follow the theme's either: in a direction that isn't the app language's, it lies over the back button.
- ⚠️ **Tiles:** Wear OS 5 and 6 draw every Tile from left to right, also on a watch in Arabic. The texts in it still run as their first
  letter does.
- ⚠️ **Digits:** .NET writes 0 to 9 in every culture. What the watch writes itself, its clock, the [dates and
  timers](#times-and-timers) of a `Label` and the number of a `Stepper`, has the digits of the user's region, such as ٣ in Egypt. For the
  same ones in a text of the app, take them from `CultureInfo.CurrentCulture.NumberFormat.NativeDigits`.
- **In the preview,** "Right-to-left" at the top turns the layout around in any language, as `?rtl=true` in the address does. In live mode
  an Apple Watch has the live host's language, which is English, so the theme has to say `RightToLeft`.

## The app's lifetime

The app that `CreateWatchiousApp` builds lives as long as its process, on both watches: it is created when the process
starts, `AddHostedService` services start with it, and singletons keep their state until the process ends. The pages live
as long as the screen that shows them.

On Wear OS the screen (the activity) comes and goes, and Android also starts the process without one, for a broadcast
receiver, a service or a job. Such code gets the app's services from `WatchiousProcess`:

```csharp
[BroadcastReceiver(Exported = false)]
public class SyncReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        WatchiousProcess.App.Services.GetRequiredService<SyncService>().Start();
    }
}
```

- When the user opens the app again while its process still runs, it shows the pages it had open, created anew, with
  the singletons as they were.
- Without a screen, `IAppLifecycle.State` is `Background`, navigation changes the stack that the next screen shows, and
  asking for a permission or setting `KeepScreenOn` throws `InvalidOperationException`.
- An app needs no `Application` class. Its `MainActivity` is a `WatchiousActivity` with nothing in it.

**When the watch ends the app.** Both watches end apps in the background, often and without a word. The next time the user
opens the app, Watchious opens the same pages again, by their routes. A page starts anew, except for what it keeps in its
`IPageState`:

```razor
@code {
    private int count;

    [CascadingParameter]
    public IPageState State { get; set; } = default!;

    protected override void OnInitialized() => count = State.Get("count", 0);

    private void Increment() => State.Set("count", ++count);
}
```

- Each page on the stack has its own values, which go away with it. It has the methods of `IPreferences`, which is for what
  the app keeps for good.
- An app that is opened on a page, by a notification or a link, shows that page instead.
- The app starts at its root page after the user closed it (Wear OS), and after it ended while it was on the screen (watchOS).
- ⚠️ Neither watch promises that `Dispose` or a hosted service's `StopAsync` runs when the app ends. Save when the data
  changes, or when `IAppLifecycle.StateChanged` says `Background`.

## Errors

A page that throws shows a native "Something went wrong" with "Back" and "Retry" ([or your words for them](#localization)) instead of its
content, and the rest of the navigation stack keeps working. In a Debug build it also shows the exception. "Retry" creates the page anew.

- `<ErrorBoundary>` keeps an error in one part of a page: a component inside it that throws is replaced by the
  boundary's `ErrorContent`, or by the same message. As in Blazor, an event handler belongs to the component whose markup
  it is written in, so one written in the page fails the page, also when its button is inside the boundary.
- What no page can catch, such as an exception while the app starts or in an `async void` method, is shown over the app:
  with the exception in a Debug build, as a short message in a Release build. It covers a modal page and a prompt too; an alert or an
  action sheet on an Apple Watch is answered first.
- A handler of a watch API's event (a sensor, location, heart rate, phone message...) that throws is shown over the app in
  a Debug build only. Release logs it and runs on.
- ⚠️ Don't show the `Message` of .NET's own exceptions to the user. In a Release build it is only a name, such as
  `Arg_TimeoutException` ([why, and how to have the text in a log](docs/troubleshooting.md#where-the-logs-are)).
- `builder.Services.AddSingleton<IWatchiousErrorHandler, MyCrashReporter>()` gives the app every one of these exceptions,
  for example to forward them to a crash reporter. Watchious logs them too.
- An exception on another thread, which nothing awaits (`new Thread`, `ThreadPool`), ends the app, as anywhere in .NET. The
  handler above gets it first, and the watch records it as a crash, so that it is among the store's crash reports.
- ⚠️ **On Apple Watch, a C# null dereference ends the app** without passing any of these
  (see [Platforms](#platforms)): check for null instead of catching `NullReferenceException`.

## Phone messaging, health and push notifications

Thirteen optional packages, each added and registered by the app, and [the map](#maps), which only needs to be added. `$(WatchiousVersion)` is the version of the SDK the app
uses, which these packages match:

```xml
<PackageReference Include="Kebechet.Watchious.Messaging" Version="$(WatchiousVersion)" />
<PackageReference Include="Kebechet.Watchious.Health" Version="$(WatchiousVersion)" />
<PackageReference Include="Kebechet.Watchious.Push" Version="$(WatchiousVersion)" />
<PackageReference Include="Kebechet.Watchious.Glance" Version="$(WatchiousVersion)" />
<PackageReference Include="Kebechet.Watchious.ActivityRecognition" Version="$(WatchiousVersion)" />
<PackageReference Include="Kebechet.Watchious.Maps" Version="$(WatchiousVersion)" />
<PackageReference Include="Kebechet.Watchious.Bluetooth" Version="$(WatchiousVersion)" />
<PackageReference Include="Kebechet.Watchious.Audio" Version="$(WatchiousVersion)" />
<PackageReference Include="Kebechet.Watchious.Media" Version="$(WatchiousVersion)" />
<PackageReference Include="Kebechet.Watchious.FoundationModels" Version="$(WatchiousVersion)" />
<PackageReference Include="Kebechet.Watchious.InAppBilling" Version="$(WatchiousVersion)" />
<PackageReference Include="Kebechet.Watchious.Authentication" Version="$(WatchiousVersion)" />
<PackageReference Include="Kebechet.Watchious.AppIntents" Version="$(WatchiousVersion)" />
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off these `PackageReference`s
and give each `Kebechet.Watchious.*` package the solution uses a `PackageVersion` there, at the SDK's version written
out: `<PackageVersion Include="Kebechet.Watchious.Health" Version="<version>" />`. A library project of the solution,
such as one with the pages, has no `$(WatchiousVersion)`: only a project on the SDK has it. In the app, the SDK ignores
the entries of the packages it adds itself (Controls, the hosts and Preview) and uses its own version. An update
changes the SDK's version and these entries together; the build warns about one left at an older version
([`WATCHIOUS022`](docs/troubleshooting.md#watchious022)).

```csharp
builder.Services.AddPhoneMessaging();   // Kebechet.Watchious.Messaging: inject IPhoneMessaging
builder.Services.AddWatchiousHealth();  // Kebechet.Watchious.Health: inject IHealthService
builder.Services.AddPushNotifications(); // Kebechet.Watchious.Push: inject IPushNotifications
builder.AddComplication<StepsComplication>("steps"); // Kebechet.Watchious.Glance: inject IComplications
builder.AddGlanceCard<StepsCard>("steps"); // Kebechet.Watchious.Glance: inject IGlanceCards
builder.AddControlToggle<RemindersToggle>("reminders"); // Kebechet.Watchious.Glance: inject IControlToggles
builder.AddWatchFace(); // Kebechet.Watchious.Glance: inject IWatchFace
builder.Services.AddActivityRecognition(); // Kebechet.Watchious.ActivityRecognition: inject IActivityRecognition
builder.Services.AddMaps(); // Kebechet.Watchious.Maps: inject IGeocoding and IMap
builder.Services.AddBluetooth(); // Kebechet.Watchious.Bluetooth: inject IBluetooth
builder.Services.AddAudio(); // Kebechet.Watchious.Audio: inject IAudioManager
builder.Services.AddMediaPlayer(); // Kebechet.Watchious.Media: inject IMediaPlayer
builder.Services.AddPrivateCloudCompute(); // Kebechet.Watchious.FoundationModels: inject IPrivateCloudCompute
builder.Services.AddInAppBilling(); // Kebechet.Watchious.InAppBilling: inject IInAppBilling
builder.Services.AddAppleSignIn(); // Kebechet.Watchious.Authentication: inject IAppleSignInAuthenticator
builder.Services.AddCredentialManager(); // Kebechet.Watchious.Authentication: inject ICredentialManager
builder.AddAppIntent<StartRun>("start_run"); // Kebechet.Watchious.AppIntents: write an IAppIntent, inject IActionButton
```

- **`Kebechet.Watchious.Messaging`** talks to a MAUI phone app that uses
  [Plugin.Maui.WearableMessaging](https://github.com/Clinical-Support-Systems/Plugin.Maui.WearableMessaging)
  unchanged: messages, messages with an answer, the application context, and user infos and files, which arrive even when
  the other side is closed or out of range (see "Phone messages" below). An Android phone app answers with a
  message whose `_replyToId` is the message's `_requestId`, since the plugin has no `ReplyHandler` on Android. On
  Wear OS the package uses the Wearable Data Layer (Play Services) in the plugin's format, and advertises the
  `wearable_app` capability the plugin looks for;
  the phone and watch apps must share the applicationId and signing key. On watchOS it uses WatchConnectivity; the
  watch app must be the iPhone app's companion, installed from inside it (see "Companion apps").
  `samples/Watchious.Samples.Phone` is a MAUI phone app with the plugin for testing it; with
  `--watchious-phone=check,hello,ask,context,info,break,workout,file` it presses its own buttons and logs to the console, on iOS from the
  arguments of `xcrun devicectl device process launch` (which .NET for iOS leaves out of
  `Environment.GetCommandLineArgs()`, so the sample reads them from `NSProcessInfo`).
  Messages, answers and the application context go both ways between a Galaxy Watch7 and a Pixel 6, and between an
  Apple Watch SE 3 and an iPhone SE.
  ⚠️ **On iOS, don't await the plugin's `SendMessageAsync` yet.** In 0.6.5 it completes only when sending fails, so
  for a delivered message the `await` never returns
  (https://github.com/Clinical-Support-Systems/Plugin.Maui.WearableMessaging/issues/5, fixed in
  https://github.com/Clinical-Support-Systems/Plugin.Maui.WearableMessaging/pull/6). The phone sample doesn't await it
  on iOS until a release has that fix.
- **`Kebechet.Watchious.Health`** does what a watch does with health data: permissions, live workouts with heart
  rate, calories, distance, pace, route, laps and goals, a workout live on the iPhone, the heart rate without a workout, today's steps, and on an Apple Watch
  what it keeps in Health (the last days' steps, sleep, rings, mindful sessions...), with
  [Kebechet.Maui.Health](https://github.com/Kebechet/Maui.Health)'s service names (`IHealthService`, `Activity.Start/Pause/Resume/End`). Its data types are Maui.Health's own (`WorkoutDto`, `HeartRateDto`,
  `ActivityType`, `WorkoutSession`...), from the MAUI-free `Kebechet.Types.Health`, so a watch workout reaches a
  phone app that uses Maui.Health as the same type. Wear OS uses Health Services, and asks for its permissions
  itself; watchOS uses HealthKit (`HKWorkoutSession` with `HKLiveWorkoutBuilder`) and needs the entitlement `HealthKit`
  and the usage descriptions `HealthRead` and `HealthWrite` ("Permissions and capabilities"); the build fails without them
  (`WATCHIOUS012`). The package adds the background modes a workout needs, `workout-processing` and,
  for sounds and haptics during it, `audio` (`<WatchiousWorkoutAudio>false</WatchiousWorkoutAudio>` leaves that one out).
  `RequestPermissions` throws `HealthDataTypeNotSupportedException` for a type the package doesn't offer, and
  `GetPermissionStatuses` tells what is allowed without asking. `Activity.GetCapabilities()` tells which workouts the watch has
  and what it measures during each: most of `ActivityType`, with swims in a pool and in open water ("Which workouts",
  "What a workout measures" and "Permissions" in the [package's README](src/Watchious.Health/README.md)).
  With `<WatchiousWorkoutRoutes>true</WatchiousWorkoutRoutes>` a workout also records the user's way with the GPS
  (`WorkoutOptions.RecordRoute`, "The route" there).
  `HeartRate.Start()` brings the heart rate without a workout, live on Wear OS and as the watch records it on watchOS, and an
  `IHeartRateHandler` gets it while the app is closed ("The heart rate without a workout" there).
  `Today` has the steps, the distance, the floors and the energy since midnight ("What the user did today" there; the sample's
  Device > Steps shows them with a goal).
  A workout keeps running when the user leaves the app: on watchOS its `HKWorkoutSession` keeps the app running, and
  on Wear OS a foreground service does, with an ongoing activity on the watch face that brings the user back. When the
  app starts again, `Activity.GetActive()` returns the running workout, with its title and pauses; its heart rate
  summary counts what the app saw while it was open. After a crash, watchOS hands the app its running session back
  (`recoverActiveWorkoutSession`): on an Apple Watch SE 3, an app killed during a run started again with the workout
  and its heart rate, and could resume and end it. On Wear OS the foreground service has a small process of its own, so
  Health Services runs the workout on while Android starts the app again, about a second later ("When the app dies during a
  workout" in the package's README).

  ⚠️ A workout can end without `Activity.End()`: another app starts one (a watch runs one at a time), the user takes a
  permission away, or the watch gives up. An app saves its workouts in an `IWorkoutHandler`, which gets every finished one with
  the reason, also when no page is open or the app was killed ("When a workout ends" in the
  package's README).

Each package brings its native part: on Wear OS a Java module, built with Gradle next to the host (Push has none: it uses
Firebase's library), and a Swift file that the SDK compiles into the watchOS host (`WatchiousWatchOSHostSource`).

### Phone messages

`IPhoneMessaging` has five ways to send, for different needs. `IPhoneMessageHandler` gets what the phone sends, also when the
watch app is closed; its events are for a page that is open:

```csharp
builder.Services.AddPhoneMessaging();
builder.Services.AddPhoneMessageHandler<PlanUpdates>();

public sealed class PlanUpdates(IPlans plans) : IPhoneMessageHandler
{
    public async Task OnUserInfoReceivedAsync(IReadOnlyDictionary<string, string> userInfo, CancellationToken cancellationToken)
    {
        await plans.SaveAsync(userInfo["plan"], cancellationToken);
    }

    // The phone app's latest state, for what doesn't need every value on the way there.
    public async Task OnApplicationContextChangedAsync(IReadOnlyDictionary<string, string> context, CancellationToken cancellationToken)
    {
        await plans.SetGoalAsync(context["goal"], cancellationToken);
    }
}
```

| Call | Arrives | When the other side is closed |
|---|---|---|
| `SendMessageAsync`, `SendMessageWithReplyAsync` | Now, or the call fails | Phone → Wear OS starts the watch app for it. Phone → watchOS fails. Watch → iPhone starts the phone app in the background. Watch → Android gets lost |
| `SendMessageWhenReachableAsync` | Once the phone is reachable, while the watch app still runs | As above |
| `UpdateApplicationContextAsync` | Later, and only the newest one | Phone → watch starts the watch app for it. Watch → phone waits for the phone app's next start |
| `TransferUserInfoAsync` | Every one, in order, also later | Phone → watch starts the watch app for it |
| `TransferFileAsync` | Every file, also later | As a user info |

- **A user info that a handler couldn't handle comes again:** `OnUserInfoReceivedAsync` that throws gets the same one at the next
  start of the app. In an app without a handler, a user info waits for the first subscriber of `UserInfoReceived`.
- **An application context goes to the handlers once**, and again at the next start if one of them throws. The watch keeps the
  newest one: pages read it in `ReceivedApplicationContext`, also after a restart.
- **Files** go to an `IPhoneFileHandler` (`AddPhoneFileHandler<T>()`) and the `FileReceived` event, by the same rules. The file
  is in the app's own folder then, and stays there until the app moves or deletes it:

  ```csharp
  public async Task OnFileReceivedAsync(PhoneFile file, CancellationToken cancellationToken)
  {
      File.Move(file.Path, Path.Combine(plansFolder, file.Name), overwrite: true);
  }
  ```

  ```csharp
  var transfer = await PhoneMessaging.TransferFileAsync(recordingPath, new Dictionary<string, string> { ["exercise"] = "Squat" });
  await transfer.Completion;
  ```

  On watchOS `Completion` means that the phone has the file, and `Progress` tells how far it is. Wear OS reports neither:
  there it means that the Data Layer has the file and takes it to the phone. `Cancel()` works on both.
- ⚠️ **On Android, the plugin (0.6.5) doesn't store a file from the watch:** its `FileTransferCompleted` names a file that isn't
  there. The phone app reads it from the Data Layer, as
  [WatchFiles.cs](https://github.com/Kebechet/Watchious/blob/main/samples/Watchious.Samples.Phone/Platforms/Android/WatchFiles.cs)
  of the phone sample does.
- ⚠️ **Apple's simulators don't transfer user infos and files**, and still report a file as sent. Test both on real devices.
- **An object instead of a dictionary** goes as JSON in the value `payload`, with a type info from the app's own
  `JsonSerializerContext`, which NativeAOT needs. All calls that take a dictionary have such an overload:

  ```csharp
  await PhoneMessaging.SendMessageAsync(goal, AppJsonContext.Default.GoalDto);                // on the watch
  var goal = JsonSerializer.Deserialize<GoalDto>(args.Data["payload"]);                       // on the phone, with the plugin

  if (args.TryGetPayload(AppJsonContext.Default.PlanDto, out var plan)) { … }                 // on the watch, the other way
  ```

  A finished workout goes to the phone with `WorkoutJson.TypeInfo`
  ([more](https://github.com/Kebechet/Watchious/blob/main/src/Watchious.Health/README.md#the-workout-on-the-phone)).

- ⚠️ **On Android, a closed phone app misses user infos:** the plugin (0.6.5) raises `UserInfoReceived` only for what arrives
  while the phone app runs. They stay in the Data Layer for at least 30 days, so a phone app can read the ones
  it missed itself (`DataClient.GetDataItemsAsync`, paths that start with `/userinfo/`), or take them with a service that also
  runs when it is closed, as
  [WatchWorkoutService.cs](https://github.com/Kebechet/Watchious/blob/main/samples/Watchious.Samples.Phone/Platforms/Android/WatchWorkoutService.cs)
  of the phone sample does.
- **For a complication, a Tile or a Smart Stack card**, an iPhone app has a transfer that reaches the watch at once
  ([how](docs/system-integration.md#from-the-phone-or-a-server)).
- **`IsCompanionAppInstalledAsync` and `ReachabilityChanged`** tell "install the phone app" from "the phone is away". ⚠️ On
  Wear OS both work only if the Android phone app advertises a capability, which the plugin doesn't do itself. Add
  `Platforms/Android/Resources/values/wear.xml` to the phone app:

  ```xml
  <resources>
      <string-array name="android_wear_capabilities" translatable="false">
          <item>watchious_phone_app</item>
      </string-array>
  </resources>
  ```

### Complications, Tiles, Smart Stack cards and controls

`Kebechet.Watchious.Glance` shows something of the app where the app isn't open. A class of the app says in C# what it is, and the watch
keeps it, so that it needs no app to run:

- [Complications](docs/system-integration.md#complications) on the watch face: a text, a ring, an icon or a time that counts.
- [Cards](docs/system-integration.md#cards), which are Tiles on Wear OS and are in the Smart Stack of an Apple Watch: a ring, a text or up to
  three rows, and up to two buttons that open pages. An Apple Watch can also
  [show one by itself](docs/system-integration.md#when-an-apple-watch-shows-it-by-itself) when it is of use.
- [Controls](docs/system-integration.md#controls-in-the-control-center) in the Control Center of an Apple Watch: a button that opens a page or
  runs an App Intent, and a switch.

It also puts [a watch face](docs/system-integration.md#a-watch-face-for-wear-os) of the app onto watches with Wear OS 6 and later, from an XML
file in Google's Watch Face Format.

### Push notifications

`Kebechet.Watchious.Push` gets what the app's server sends, through Apple's push service (APNs) on watchOS and Firebase Cloud
Messaging (FCM) on Wear OS. The server sends to each of them itself:

```csharp
builder.Services.AddPushNotifications();
builder.Services.AddPushHandler<ChatPushes>();

public sealed class ChatPushes(IChats chats) : IPushHandler
{
    public Task OnReceivedAsync(PushMessage message, CancellationToken cancellationToken) => chats.SyncAsync(message.Data["chat"], cancellationToken);

    public Task OnTokenChangedAsync(string token, CancellationToken cancellationToken) => ...
}
```

```csharp
var token = await Push.RegisterAsync();              // at each start of the app: send it to the server
await Notifications.RequestPermissionAsync();        // ILocalNotifications: for the pushes that show something
```

| | Wear OS | watchOS |
|---|---|---|
| Set up | `google-services.json` of the Firebase project in `Platforms/WearOS` | `<WatchiousEntitlement Include="PushNotifications" />` in the project, with Push Notifications turned on for the App ID |
| The token | The [Firebase installation ID](https://firebase.google.com/docs/cloud-messaging/migrate/tokens-to-fids) (`fid` in the FCM request), which replaces FCM's registration tokens | The APNs device token in hexadecimal |
| A push that shows something | `notification` | `aps.alert` |
| A push with only data, which runs the handler with the app closed | `data` alone, with `"priority": "high"` under `android` if it can't wait | `"content-available": 1` in `aps`, sent with `apns-push-type: background` and `apns-priority: 5` |

- The handler runs for every push with only data, and for an alert while the app is on the screen. Otherwise the watch shows
  the alert without the app.
- A push with only data can also [change a complication or a card](docs/system-integration.md#from-the-phone-or-a-server), with the
  app closed.
- ⚠️ The handler has about 8 seconds. For a longer download use `IBackgroundTransfers`.
- ⚠️ watchOS holds back pushes with only data: Apple advises
  [two or three an hour at the most](https://developer.apple.com/documentation/usernotifications/pushing-background-updates-to-your-app).
- A `watchious_route` among the server's own values opens that page when the user taps the alert.
- On watchOS, `aps.category` names a category of `ConfigureNotifications`, and `INotificationHandler` gets the tap and the
  actions, with the Id 0. ⚠️ On Wear OS an alert has no actions, and a tap on one that Android showed doesn't reach
  `INotificationHandler`. Send only data there and show it with `ILocalNotifications` in the handler to have both.
- On Wear OS, `android.notification.channel_id` names a channel of `ConfigureNotifications`.
- In the preview, `IsSupported` is false and `RegisterAsync` throws `FeatureNotSupportedException`.

### System callbacks for your own package

Some callbacks reach only the app object: a tap on a notification, a link, a push token. A package gets them through an
extension of each host, and an app without the package has none of its code or frameworks.
[Watchious.Samples.HostEvents](https://github.com/Kebechet/Watchious/tree/main/samples/Watchious.Samples.HostEvents) is a
small one that logs them.

- **Wear OS:** a class that implements `IWatchiousActivityExtension` (`Kebechet.Watchious.Hosts.WearOS`), registered as a
  singleton. `WatchiousActivity` calls its `OnCreate`, `OnNewIntent`, `OnActivityResult`, `OnRequestPermissionsResult` and
  `OnDestroy`. ⚠️ `OnNewIntent` needs `LaunchMode = LaunchMode.SingleTop` on the app's `MainActivity`, which the template
  sets. What has to run when the process starts, also without a screen, is an `IHostedService`.
- **watchOS:** a Swift class that implements `WatchiousHostExtension`
  ([HostExtensions.swift](https://github.com/Kebechet/Watchious/blob/main/platforms/watchOS/Host/HostExtensions.swift)):
  launch, notification responses, `onOpenURL`, `onContinueUserActivity`, workout recovery and extended runtime sessions.
  The package's targets file names the class, and the SDK creates it when the app starts:

  ```xml
  <WatchiousWatchOSHostSource Include="$(MSBuildThisFileDirectory)..\host\watchOS\*.swift"
                              HostExtensionType="MyExtension" HostCapabilities="RemoteNotifications" />
  ```

  `HostCapabilities` turns on what the host otherwise leaves out, because it changes every app that has it:
  `RemoteNotifications` (`WatchiousRemoteNotificationExtension`; App Store Connect then expects the push entitlement) and
  `BackgroundTasks` (`WatchiousBackgroundTaskExtension`, for kinds of background tasks other than those of
  `IBackgroundTasks`).

A package can bring [native views](#native-views) of its own the same way, with `NativeViewSource` on such an item and its Android
library.

## Running, logs and quick changes

`dotnet run` builds the app, starts it on a watch, a simulator or an emulator, and shows what it logs until Ctrl+C, which on
watchOS also ends the app:

```bash
dotnet run -f net10.0-android                                   # asks which one, when there are several
dotnet run -f net10.0-watchos --list-devices                    # the simulators and the Apple Watches paired with the Mac
dotnet run -f net10.0-watchos --device <UDID>                   # that one, without asking
dotnet run -f net10.0-watchos -- --watchious-route=/detail/7    # watchOS: the app's launch arguments, after --
```

- **What it shows:** `ILogger`, `Console.WriteLine` and an unhandled exception with its C# stack. On Wear OS that is the app's
  part of logcat and Android's errors; `-p:WatchiousLogcatFilter="*:V"` shows everything the app's process writes, in
  [logcat's own filter language](https://developer.android.com/tools/logcat#filteringOutput).
  [Where the logs are](docs/troubleshooting.md#where-the-logs-are) has the way to an app that already runs.
- `dotnet run` from Windows works the same with `-p:WatchiousRemoteMac=user@host`: the devices are the Mac's.
- An Apple Watch needs a build for it, signed: `-r ios-arm64`, as in "Project and packaging".
- ⚠️ **A script or a CI job uses `dotnet build -t:Run`,** which starts the app and returns. `dotnet run` waits for Ctrl+C.

How soon a change of C# or Razor shows up:

| Where | Command | A change shows |
|---|---|---|
| The preview | `dotnet watch -f net10.0` | At once, by [Hot Reload](#hot-reload); the page keeps its state |
| Any watch, in [live mode](#preview-inspector-and-live-mode) | `dotnet watch -f net10.0 -- --live` | The same, on the watch; nothing is installed |
| Wear OS, an app on [.NET 11](#net-11) | `dotnet watch -f net11.0-android` | In about a second on the watch, by Hot Reload; the page keeps its state |
| Wear OS on .NET 10 | `dotnet run -f net10.0-android` | After a build and an install. ⚠️ Hot Reload doesn't work there ([WATCHIOUS026](docs/troubleshooting.md#watchious026)) |
| watchOS | `dotnet run -f net10.0-watchos` | After a build and an install. NativeAOT has no Hot Reload |

A watchOS build compiles the SwiftUI host only when its sources, its settings or Xcode changed. On a Mac mini, building and
starting the Counter sample in the simulator after a change of C# takes 20 seconds, 37 without that.

### Hot Reload

`dotnet watch`, or an IDE's Hot Reload, changes the app while it runs: markup, `@code`, services, and new pages with their routes. A page
that failed is tried again with the changed code. The first change takes a second or two, the ones after it a fraction of a second. For the
others:

| Change | What to do |
|---|---|
| One that [.NET can't apply](https://learn.microsoft.com/visualstudio/debugger/supported-code-changes-csharp), such as a class that becomes a struct, and the first `@page` of an app | Let `dotnet watch` start the app again: it asks, or doesn't with `DOTNET_WATCH_RESTART_ON_RUDE_EDIT=1`. The preview's page and the live host then show the app again by themselves. |
| `CreateWatchiousApp`: services, the theme, routes added there | It ran when the app started. Reload the preview's page, which starts the app again; in live mode, press Ctrl+R in `dotnet watch`. |
| A picture, or a text in a `.resx` file | Ctrl+R in `dotnet watch`, which builds and starts the app again. |

### Launch profiles

The template's `Properties/launchSettings.json` has the profiles `Preview`, `Live` and `Inspector` for the `net10.0` framework. Visual Studio
lists them at its start button, so live mode can be debugged without typing its argument. `dotnet run` takes them by name:

```bash
dotnet run -f net10.0 --launch-profile Live      # as -- --live
dotnet watch -f net10.0 --launch-profile Live    # with Hot Reload
```

An app from before can copy [that file](src/Watchious.Templates/content/watchious/Properties/launchSettings.json). No app gets it into its package.

## Preview, inspector and live mode

NativeAOT has no C# debugger on Apple Watch, so Watchious brings two development pages and a live mode:

- **Preview:** `dotnet run -f net10.0` (or the `net10.0` framework picked in Visual Studio) runs the app on the
  desktop and opens a page that renders it in a Wear OS or Apple Watch frame. The page applies the same patches
  as the watch hosts and sends clicks, toggles and text back as events. The app runs in the desktop process, so
  breakpoints in its pages and services work. The watch APIs have [stand-ins](#the-simulated-watch). The list at the
  top of the page changes the watch: every Apple Watch size that watchOS 27 runs on, and small, large, square and
  rectangular Wear OS watches. The app gets the new size (`IDeviceDisplay`) and shows its open pages again. The list beside it has the text
  sizes of the watch's settings. An app in several [languages](#localization) has a list of them, too, and "Right-to-left" turns the
  [layout](#right-to-left-layout) around.
- **All watches:** the link of that name on the preview's page, or `http://localhost:5290/watches?route=/settings`, shows one page of the app
  on several watches side by side, with their normal and with the largest text. Each of them runs an app of its own that you can click through.
  What else the address says is for all of them, such as `&language=sk`, `&rtl=true` or `&ambient=true`, and
  `&watches=small,large,rectangular&textSizes=Normal,Large,Largest` picks others, by the names that they have in the address of the preview's page.
- **Inspector:** `dotnet run -f net10.0 -- --inspector` starts a page that mirrors an app running on a watch,
  simulator or emulator, next to its live UI tree and a log of patches, events and errors. Clicks on the mirror
  happen in the app on the watch. A Debug build of the app connects when it is started with the inspector's address,
  which `dotnet run` prints with its [token](#the-token):
  - Wear OS: `adb reverse tcp:5292 tcp:5292`, then
    `adb shell am start -S -n <package>/<activity> --es watchious_inspector http://localhost:5292/<token>/inspector/app`
    (`-S` restarts the app if it is open, since it reads the address when it starts).
  - watchOS: the launch argument `--watchious-inspector=http://<computer>:5292/<token>/inspector/app`, for example
    `dotnet build -t:Run -f net10.0-watchos -p:WatchiousLaunchArguments=...`. A watch, or a simulator on another
    computer (the Mac of a remote build), needs the inspector started with `--urls=http://0.0.0.0:5292`.
  - The app talks to the inspector with plain HTTP requests, because a real Apple Watch gives apps URLSession's
    HTTP(S) but no sockets, and WebSockets only while an app streams audio or runs a call
    (https://developer.apple.com/documentation/technotes/tn3135-low-level-networking-on-watchos); an earlier
    WebSocket version was refused on an Apple Watch SE 3. Debug watch builds allow plain HTTP on the local network
    (`NSAllowsLocalNetworking`). The HTTP version works on an Apple Watch SE 3, with clicks from the page and live
    sensor values.
  - A [`Virtualize`](#long-lists) has the rows there that are near the watch's screen, and empty places for the others.
  - Below the mirror are the app's [complications and cards](docs/system-integration.md#working-on-complications-and-cards), as the watch has
    stored them. "Update all" asks the app for new ones.
  - ⚠️ **Keep the watch's screen on.** watchOS runs an app only while its screen is on: an app started while the
    screen is off stays in the background, suspended, and reaches the inspector once the user raises the wrist.
- **Live mode:** `dotnet run -f net10.0 -- --live` runs the app's C# on the computer, where a .NET debugger works (to
  debug it, start the `net10.0` framework from the IDE with the [profile](#launch-profiles) `Live`), and a live host, a watch host app
  without .NET, draws it on a watch, an emulator or a simulator with the real Compose and SwiftUI controls. Taps go
  back to the computer, [Hot Reload](#hot-reload) changes what the watch shows, and when the app is started again, the live host starts over by itself. Some of the watch APIs are
  [the watch's own](#the-watch-in-live-mode), such as haptics, sensors and notifications. The others are the preview's [stand-ins](#the-simulated-watch), which
  a page on the computer changes (`dotnet run` prints its address). The live host talks plain HTTP to the computer, like the inspector's app side.
  Kebechet.Watchious.Sdk ships the live hosts, and `dotnet build -t:WatchiousLive` starts one, as `-t:Run` starts the
  app. Either side can start first: the live host retries until it reaches the app.
  - ⚠️ **Keep `-tl:off` in `dotnet build -t:WatchiousLive` to see what it prints:** where the live host runs, how to
    start the app, the Apple Watch's screen warning, and on Windows that the ssh tunnel to the Mac stays open until
    Ctrl+C. Since .NET 9, `dotnet build` in a terminal hides a build's messages (with `-v:d` it shows them, but only
    once the build has ended), so without `-tl:off` the command shows only a running target, and the tunnel looks
    like a build that hangs.
  - Wear OS: `dotnet build -t:WatchiousLive -tl:off -f net10.0-android` installs the live host, an app of its own
    (`com.kebechet.watchious.live`), on the emulator or on a watch connected to adb, runs
    `adb reverse tcp:5293 tcp:5293` and starts it. `-p:Device=<serial>` picks one of several devices
    (`adb devices`). The live host is built once for every app. It gets the app's images (`<Image Source>`) from the
    computer each time the app starts there, but has none of its [native views](#native-views).
  - watchOS simulator: `dotnet build -t:WatchiousLive -tl:off -f net10.0-watchos` builds the live host on the Mac,
    from the SwiftUI host's sources and `LiveRuntime.swift` in place of .NET, with the app's images and native views, and starts it in
    the simulator, next to the app. On Windows, with `-p:WatchiousRemoteMac=user@host` as for a remote build, the Mac
    builds and starts it, and the command then keeps an ssh tunnel open from the Mac's port 5293 to this computer's
    until Ctrl+C, the remote-Mac version of `adb reverse`. The app on Windows still listens on localhost only. A port
    already in use on the Mac fails the command before the live host starts.
  - Apple Watch: `dotnet build -t:WatchiousLive -tl:off -f net10.0-watchos -r ios-arm64 -p:WatchiousDevice=<watch>
    -p:WatchiousLiveUrl=http://<computer>:5293`. A watch
    installs only what the app's profile signs, so the live host is signed as the app itself and replaces it on the
    watch until the app is run again (`-t:Run`). The watch reaches the computer over the network, so the app is
    started with `--urls=http://0.0.0.0:5293`. ⚠️ **Keep the watch's screen on:** watchOS suspends an app whose
    screen is off, the live host too, until the user raises the wrist. ⚠️ **Open it on the watch:** watchOS doesn't
    bring an app started from the Mac to the front, so the watch can stay on its app grid while the live host runs
    behind it; tap Watchious Live, which has a default icon and stands in for the app.
  - `WatchiousLivePort` (default 5293) and `WatchiousLiveUrl` (default `http://localhost:<port>`) tell the live host
    where the app runs. Another port goes to both sides: `--urls=http://localhost:<port>` to the app and
    `-p:WatchiousLivePort=<port>` to the target, and each prints the other's command with it.
  - Without `--urls`, live mode listens on this computer only.
  - Tried in the Wear OS emulator and the watchOS simulator (from a Mac, and from Windows through the tunnel), on a
    Galaxy Watch7 over adb, and on an Apple Watch SE 3 with the app on Windows (`0.0.0.0`): the page, taps, and a
    restart of the app, after which the live host starts over by itself.
  - Inside this repository the samples use the live hosts' sources: `./gradlew :live:assembleRelease` in
    `platforms/WearOS` builds the Wear OS one first.

### The watch in live mode

The app's C# runs on the computer, but these work on the watch that draws it, also with a breakpoint in the page:

| API | In live mode |
| --- | --- |
| `IHaptics`, `IVibration` | Played on the watch |
| `IDeviceDisplay` | The watch's screen, and `KeepScreenOn` keeps it on. An Apple Watch needs the app's [`WatchiousRuntimeSession`](#watch-apis) for it, which the live host takes over. |
| `ISemanticScreenReader` | TalkBack or VoiceOver says the text |
| `IBattery`, `IThermalStatus` | The watch's, with their events |
| `IAppLifecycle`, `IAmbientMode` | Whether the live host is on the screen, and whether that is dimmed |
| `IAccessibilitySettings` | The user's on the watch |
| `IOffBodySensor` (Wear OS) | Whether the watch is worn |
| `IHardwareButtons` (Wear OS) | The watch's extra buttons. ⚠️ A press never goes on to Android, as the computer is too far away to ask the app first. |
| `IDeviceInfo` | The watch's model, name and system version, and on an Apple Watch the wrist and the crown's side |
| `IAccelerometer`, `IGyroscope`, `IMagnetometer`, `ICompass`, `IBarometer`, `IOrientationSensor`, `IPedometer`, `IAltimeter`, `IDeviceMotion` | The watch's sensors. They read more often than the connection carries, so the app gets the latest reading of each, not every one. |
| `IGeolocation` | Where the watch is, while the live host is on its screen |
| `ILocalNotifications` | The watch shows them, with their actions, text input and picture, and tells the app what the user does with them. It also keeps the scheduled ones, so they come while the live host is closed, too. |
| `IPermissions` | The watch asks for notifications, the location and the physical activity, an Apple Watch also for the microphone and Bluetooth. The live host asks for itself: on Wear OS its answers are for every app in live mode. |
| `IAppInfo` | `ShowSettingsUI` opens the live host's settings (Wear OS) |

An Apple Watch asks only for what the app's project declares with `<WatchiousUsageDescription>`, and shows that text, as in the app.

A real watch without a sensor says so with `IsSupported`. What an emulator or a simulator lacks is simulated: the watchOS simulator has no
sensors at all.

Notifications come from the live host, so they have its name and icon, and on Wear OS the watch's sound instead of a `NotificationChannel`'s own.
Each time the app starts, the watch forgets the scheduled ones of the run before. If the user answers a notification while the app doesn't
run on the computer, the app gets the answer once it does and the live host is open again.

All other watch APIs are those of [the simulated watch](#the-simulated-watch), such as `ITextToSpeech` and `IRuntimeSession`, with the permissions they need. Preferences, secure storage and
files are on the computer.

On live mode's page what the watch tells is grayed out, and shows the watch's value. A watch without one leaves it to the page: the watchOS
simulator has no battery, and most Wear OS emulators no off-body sensor. To see the app with an empty battery without emptying one, or on a
walk without taking one, turn on `Simulate the watch`: all values are then the page's, also for sensors that are already on.

### The simulated watch

In the preview the app's C# runs on the computer, so the watch APIs are stand-ins there, and so are in live mode those that
[the watch doesn't have itself](#the-watch-in-live-mode). What they tell the app is set beside the watch in the preview, and in live mode on a page
of its own, whose address `dotnet run -f net10.0 -- --live` prints. The app's events come as on a watch.

| On the page | What the app sees |
| --- | --- |
| Battery, On the charger, Power saving | `IBattery`: the level, `State`, `PowerSource` and `EnergySaverStatus` |
| Heat | `IThermalStatus` |
| Online (Wear OS) | `IConnectivity`. An Apple Watch doesn't tell, so it always says `Internet`. Requests still go through the computer's network. |
| On the wrist (Wear OS) | `IOffBodySensor` |
| Extra buttons (Wear OS) | [`IHardwareButtons`](#extra-buttons): how many the watch has. A click on one, on the watch's edge or on live mode's page, presses it. |
| Always-on screen | [`IAmbientMode`](#the-always-on-screen), and in the preview the dimmed screen |
| State | `IAppLifecycle`. In the `Background` the preview shows a watch face; a click on it opens the app again. |
| Watch face | The app's [complications](docs/system-integration.md#complications), in the places of their types. A click on one is a tap, and ‹ and › go through its entries. |
| Tiles and Smart Stack | The app's [cards](docs/system-integration.md#cards), each as a Tile and as a card of the Smart Stack, also with ‹ and ›. A click on a card or on one of its buttons is a tap. |
| Control Center (Apple Watch) | The switches among the app's [controls](docs/system-integration.md#controls-in-the-control-center). A click on one is a tap. |
| Siri and Shortcuts (Apple Watch) | A button for each of the app's [intents](docs/system-integration.md#siri-and-shortcuts), and what Siri would say |
| Permissions | The user's answer when the app [asks for one](#asking-for-a-permission) |
| Speed | How the user moves: walks, runs from 7 km/h on, rides a bike from 20 km/h on, and drives from 35 km/h on. The positions, the steps of `IPedometer`, the sensors and a workout all tell of the same walk, and `IAltimeter` goes up and down with the route. |
| Heart rate | The one of [workouts and `IHealthService.HeartRate`](src/Watchious.Health/README.md#in-the-preview). `auto` fits the speed: about 100 for a walk and 150 for a run of 10 km/h, which it takes the heart a minute to reach. |
| Route | The way that `IGeolocation` follows, a [GPX file](#a-route-of-your-own) of the app |
| Position found | Off: `IGeolocation` finds no position, as indoors. `GetLocationAsync` gives `null` once its timeout is over, and `ListeningFailed` tells `PositionUnavailable`. |
| Heart rate strap near | A strap for [`IBluetooth`](#bluetooth-devices), which sends the heart rate above. Off: it is out of reach, and a connection to it ends. |
| In reach, Phone app installed | What [`IPhoneMessaging`](#a-phone-with-its-app) says of the phone |
| Accessibility | [`IAccessibilitySettings`](#animations) |

The app's notifications (`ILocalNotifications`) show over the preview's watch, and on live mode's page while `Simulate the watch` is on, with
their actions, text input and picture. A tap opens the notification's route and calls the app's `INotificationHandler`, as on a watch. Scheduled ones come at
their time, also after the page was loaded again, but not once `dotnet run` has ended.

The preview's page keeps the settings in its address, so an address such as
`http://localhost:5290/?platform=watchos&battery=15&ambient=true&permissions=Denied&route=/workout` opens the app in just that state.

- The [inspector](#preview-inspector-and-live-mode) has none of these: its app runs on a watch with the real APIs.
- Haptics are logged. In live mode the watch plays them, too.

#### A route of your own

Put GPX files, which most sport apps and route planners export, into the app project's `Simulation` folder:

```
MyWatchApp/
  Simulation/
    morning-run.gpx
```

The page's `Route` lists them by name, and the user follows the first one until you pick another. A route that ends where it starts goes
round and round, any other one there and back. The points' own times aren't used, as the speed is the one on the page. Without a GPX file
there is a built-in round of 1 km. The folder is only for the preview and live mode: no watch app contains it.

#### A phone with its app

An app with `Kebechet.Watchious.Messaging` has a phone there too. `Phone` on the page lists what the two sent each other, and sends the
watch app what the phone app would: a message, a question that waits for the watch's answer, the application context or a user info, with
values that you write as a JSON object. While the phone is out of reach or lacks the app, messages fail as on a watch, and what is
transferred waits.

By itself the phone answers a question with the question's own values, and a message not at all. What your phone app would say goes into
`Simulation/phone.json`:

```json
{
  "applicationContext": { "units": "km" },
  "answers": [
    { "when": { "question": "How are you?" }, "reply": { "answer": "Fine" } },
    { "when": { "action": "load" }, "reply": { "payload": { "id": 7, "name": "Monday" } } }
  ]
}
```

- `applicationContext` is what the watch has from the phone when the app starts.
- The first of the `answers` counts whose `when` values the message has; without `when` it fits any. A message gets its `reply` as a
  message, a question as its answer.
- A value that isn't a text, as `payload` here, arrives as its JSON, which `TryGetPayload` and `SendMessageWithReplyAsync<TRequest, TReply>`
  read.
- The phone sends no files. Those of the watch app show up in the list, and count as transferred at once.

### The token

Whoever reaches live mode or the inspector can run the app and tap in it, so both refuse a request without a secret token,
the first part of every address. It is random, one per user of the computer, and stays the same between runs, so a restarted
app keeps its live host. It is saved in `~/.watchious/development-token` (`%USERPROFILE%\.watchious` on Windows); delete the
file for a new one. `-t:WatchiousLive` reads it there. When the app runs on another computer than the target, or as another
user, add `-p:WatchiousLiveToken=<token>`, which `dotnet run` prints.

⚠️ **The connection isn't encrypted.** With `--urls=http://0.0.0.0:...`, someone who can read the network's traffic, as on an
open Wi-Fi, sees the token and the app's screens. On a remote Mac, its other accounts can see the token among the running
commands.

## Testing an app

`Kebechet.Watchious.Testing` runs the whole app inside a test, without a watch, an emulator or a window. A test finds controls by
what the user sees, uses them, and looks at what the app shows then:

```csharp
[Fact]
public async Task PlusOne_Counts()
{
    await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp);

    await watch.Find<Button>("+1").TapAsync();

    watch.Find<Label>("Count: 1");
}
```

`dotnet new watchious -n MyWatchApp --tests` makes an app with such tests, in xUnit:

```
MyWatchApp/
  MyWatchApp.slnx
  MyWatchApp/            the app: run the other commands here
  MyWatchApp.Tests/      dotnet test MyWatchApp.Tests
```

NUnit and MSTest work as well. The test project of an app that is there already targets `net10.0`, references the app, whose preview build it
runs, and has the package at the version of the app's `Kebechet.Watchious.Sdk`:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.Testing" Version="0.3.1-preview.1" />
  <ProjectReference Include="..\MyWatchApp\MyWatchApp.csproj" SetTargetFramework="TargetFramework=net10.0" />
</ItemGroup>
```

**What is on the screen.** Only the page on top counts, or the dialog over it, but with all that the user can scroll to, the shown tab of a
`TabView`, and the first child of a `ViewThatFits`.

| | |
| --- | --- |
| `watch.Find<Button>("Save")` | The one button with that text. The text is the control's `Text`, `Title`, `Header`, `Footer`, `Message` or `Placeholder`, what a `Label` says, or the `Description`. None or several of them fail the test, with a list of all that is on the screen. |
| `watch.Find<TextField>(automationId: "name")` | The one with that [`AutomationId`](#accessibility) |
| `watch.Find("Delete this workout?")` | Any kind of control, or a dialog |
| `watch.FindAll<Label>()` | All of them, from top to bottom |
| `watch.Find<Section>("Sound").Find<Toggle>()` | Only in that section, card or other control |
| `watch.WaitForAsync<Label>("Synced")`, `watch.WaitUntilAsync(() => ...)` | What shows up later: ten seconds at most, or the options' `Timeout` |
| `watch.ScrollToAsync<Label>("Walk 237")` | A row of a [`Virtualize`](#long-lists), which has only its first rows until then. It scrolls from the first one down, and waits at the end while the page loads more. |
| `watch.Route`, `watch.Title`, `watch.Describe()` | The page on top, and all that it shows as a text |

**What a user does.** Each action completes once the app has handled it, or waits for something itself, such as the answer to a dialog. It
fails when the user couldn't do it: on a disabled control, or on one of a page that is covered or closed.

| | |
| --- | --- |
| `TapAsync()`, `TapAsync(2)` | Presses a `Button`, opens a `NavigationLink`, switches a `Toggle` or `CheckBox`, chooses a `RadioButton`, or calls the `OnTapped` of the control or of the closest one around it |
| `CheckAsync()` | Taps the box of a `CheckBox` or the circle of a `RadioButton`, which matters for [one with an `OnClick`](#check-boxes-and-radio-buttons) |
| `LongPressAsync()`, `SwipeAsync(SwipeDirection.Left)` | The same for `OnLongPressed` and `OnSwiped`. A swipe also turns a `TabView`. |
| `EnterTextAsync("Milk")` | Writes into a `TextField` or an `Editor`, and confirms |
| `SetValueAsync(7)` | Moves a `Slider`, a `Stepper` or a `DigitalCrownRotation`, and lets the crown come to rest (`OnIdle`) |
| `FocusAsync()` | Touches one of them, or a `Picker`, so that [the crown turns it](#which-control-the-crown-turns). `IsFocused` tells whether it does. |
| `SelectAsync("Run")`, `SelectAsync(2)` | Turns a `Picker` or a `TabView` |
| `SelectAsync(new TimeOnly(6, 45))` | Chooses in a `TimePicker`, and with a `DateOnly` or a `TimeSpan` in a `DatePicker` or `DurationPicker` |
| `InvokeSwipeItemAsync("Delete")` | Swipes the row of a `List` that the control is in, and taps [an action beside it](#actions-beside-a-row) |
| `PullToRefreshAsync()` | Pulls the `List` down that the control is in, or the `List` itself, so that it [loads its rows again](#pull-to-refresh) |
| `RaiseNativeEventAsync("chosen", "1")` | What the app's own [native view](#native-views) or one of its parts would report, such as a tapped pin: a test has no SwiftUI view or composable |
| `watch.GoBackAsync()` | The swipe or button back, which [the page may refuse](#keeping-the-user-on-a-page). It closes a dialog without an answer. |
| `watch.OpenRouteAsync("/goal/Steps")` | What a tapped notification opens |

**The watch around the app.** The watch APIs are the [preview's stand-ins](#the-simulated-watch). Each `TestWatch` is a new watch: its
preferences and files are empty, and tests can run side by side.

```csharp
await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp, new TestWatchOptions
{
    Platform = WatchPlatform.watchOS,
    Language = "sk",                                       // "en-US" by default, whatever the computer has
    Route = "/workout",
    Device = new TestDevice { BatteryPercent = 10, PermissionAnswer = PermissionStatus.Denied },
    ConfigureServices = services => services.AddSingleton<IWeather>(new FakeWeather()),
});

watch.Device.AppState = AppState.Background;               // and later: the app gets the event
watch.Device.HeartRate = 150;
var isUsed = await watch.PressHardwareButtonAsync(HardwareButton.Stem1);
```

- `ConfigureServices` comes after the app's own registrations, so it can replace each of them. A `TimeProvider` there, such as
  `FakeTimeProvider` from `Microsoft.Extensions.TimeProvider.Testing`, is the stand-ins' clock too: a workout of an hour takes no time.
- `watch.Haptics` has what the app played, and `watch.Notifications` what it shows, to tap or to answer. In the view that an Apple
  Watch shows in one, `notification.Find<Button>("Done")` finds the controls.
- `watch.Phone` is the phone with its app: `Received` has what the watch app sent, `Answer` what the phone replies, and `Send` sends
  something itself. Without an `Answer` the app's [`Simulation/phone.json`](#a-phone-with-its-app) replies.
- `watch.Services` has the app's services, for all that isn't on the screen: `watch.Services.GetRequiredService<IDeviceDisplay>().KeepScreenOn`.

**Errors.** An exception that the app doesn't catch fails the test at its next step, although the app itself shows a page's error and
goes on. A test about just that sets `ThrowsAppErrors = false` and reads `watch.Errors`.

⚠️ A test sees what the app asks for, not how a watch draws it, such as a text that is cut off.

### On a watch, an emulator or a simulator

`RemoteWatch` does the same with the app on a real screen, with the watch's own APIs. Only its start differs, so one test can run in both:

```csharp
await using var watch = await RemoteWatch.StartAsync(new WearOSApp("com.companyname.mywatchapp"));
await using var watch = await RemoteWatch.StartAsync(new WatchOSApp("com.companyname.mywatchapp.watchkitapp"));

await watch.Find<Button>("+1").TapAsync();
watch.Find<Label>("Count: 1");
```

It starts a Debug build that is on the watch already (`dotnet build -t:Run` puts it there), talks to it as the
[inspector](#preview-inspector-and-live-mode) does, and ends it with the test. A Release build doesn't take part.

- `WearOSApp` uses `adb`. `Serial` picks one of several devices, as the environment variable `ANDROID_SERIAL` does, and `ClearsData` takes
  away what the app has stored, and its permissions. `ComputerPorts = [5294]` lets the app reach a server of the test at
  `http://localhost:5294`, as in the watchOS simulator.
- `WatchOSApp` needs a test that runs on a Mac. It uses the simulator that is open, the one that `Simulator` names, or the Apple Watch that
  `Device` names, which has to be in the Mac's network.
- An action completes once the watch shows its result. An exception of the app, also one that ends it, fails the test with the app's stack
  trace, and `watch.Log` has the app's log.
- `watch.TakeScreenshotAsync("workout.png")` saves what the watch shows, once it rests, as a picture that both stores take. For pages that need
  no taps first, [`dotnet build -t:WatchiousScreenshots`](src/Watchious.Sdk/README.md#pictures-for-the-stores) does it without a test.
- `Language = "sk-SK"` on either starts the app in that language, on Wear OS since version 4.
- What an earlier run stored is still there, and a permission question of the watch waits for a tap that no test can do: give the
  permission before, for example with `adb install -g`.
- There is one app on a watch, so these tests can't run side by side. With xUnit, `[assembly: Parallelization(Mode = ParallelMode.None)]`
  sees to that.

⚠️ `RemoteWatch` calls the app's handlers and doesn't touch the glass. It finds a button that lies outside the screen, too, and
`ScrollToAsync` doesn't move the list on the watch, whose rows are empty then. Take a picture before it.

## Project and packaging

Watchious copies MAUI's project model and packaging as closely as possible. Its packages are named
`Kebechet.Watchious.*` (the table below); the projects, assemblies and namespaces stay `Watchious.*`. They are on
nuget.org as previews; "Publishing" below says how a version goes out. `.github/scripts/pack.sh <version>` packs all of them
at one version into `artifacts/packages`: it builds the Wear OS libraries and the Wear OS live host with Gradle
first (`JAVA_HOME` a JDK 17 to 21, the Android SDK in `ANDROID_HOME`), and fails unless exactly these
`Kebechet.Watchious.*` packages come out. It packs with the android workload of the installed workload set; CI's
is `10.0.404`. ⚠️ Gradle needs Android's platform 37.0 from Android Studio or `sdkmanager`: it can't read the one that .NET's
`InstallAndroidDependencies` target installs.
`.github/scripts/check-packages.sh <package folder> <version>` then checks that each packable project's id is
`Kebechet.<project name>`, that no package depends on an old `Watchious.*` id, that the Health, Messaging and Push targets
carry their package's name (the only name NuGet imports), each package's files, and what nuget.org shows of it: its
README (`src/<project>/README.md`), the icon (`icon.png`, drawn from `icon.svg`), tags, release notes, license and
third-party notices, and a symbol package (`.snupkg`) for each package with assemblies. Inside the repository nothing
uses the packages (the samples build the SDK and libraries from source), so
`.github/scripts/package-smoke.sh <package folder> <version>` tests them in apps made with the packed template
(`dotnet new watchious`) outside the repository: the SDK version the template writes, restore, Central Package
Management, the optional packages' Swift, the code the packages' READMEs show, builds for the preview (whose pages it
then serves) and Wear OS in Release (with `--watchos`, on a Mac, for the watchOS simulator instead of Wear OS, and
`WATCHIOUS003`; with `--preview`, only the preview, which needs no workload). CI runs all three on every pull request (see "Publishing").
`.github/scripts/start-wear-apks.py <logs folder> <apk>…` starts Release APKs on a Wear OS emulator, taps the counter and
opens every page through adb. ⚠️ It removes the apps from the emulator first (`ANDROID_SERIAL` picks one of several).
`.github/scripts/watch-ipa.sh <project> <target framework> <work folder>` builds an App Store package on a Mac and checks
what is in it, with an ad hoc signature, so without a certificate or a profile.

⚠️ **Pack with CI's workload set (`dotnet workload update --version 10.0.404`), or check CI's packages instead:** with
workload set `10.0.401` on Windows, .NET for Android puts `libandroidx.graphics.path.so` into
`Kebechet.Watchious.Hosts.WearOS`'s AAR, which its notices don't name, so `check-packages.sh` fails on that package.
`10.0.404` hasn't been tried on Windows yet; the `packages` artifact of a pull request's CI run can be checked instead.

⚠️ **Pack and test only with a throwaway version such as `0.0.0-smoke.<n>`, a new one each run, never a real
version:** NuGet's global packages folder keeps every version it restores, so a locally packed real version would
later stand in for the published one on that machine, and the test refuses a version that is already there.

- **Single project**, like MAUI, through the Watchious MSBuild SDK:
  ```xml
  <Project Sdk="Kebechet.Watchious.Sdk/<version>">
    <PropertyGroup>
      <TargetFrameworks>net10.0-android;net10.0-watchos</TargetFrameworks>
      <OutputType>Exe</OutputType>
      <ApplicationId>com.companyname.myapp</ApplicationId>
    </PropertyGroup>
  </Project>
  ```
  with shared `.razor` pages, shared images in `Resources/Images` (`<Image Source="logo" />` shows
  `logo.svg`, `logo.png` or `logo.jpg`), [fonts](#fonts-of-your-own) in `Resources/Fonts`, the app's own files in `Resources/Raw`, [routes](#a-route-of-your-own) and [the phone's answers](#a-phone-with-its-app) for the preview in `Simulation`, `Platforms/WearOS` (`MainActivity`, `AndroidManifest.xml`, Android resources in `Resources/`) and
  `Platforms/watchOS` (optional: `Info.plist`, `Entitlements.plist` or MAUI's `CodesignEntitlements`, and
  `PrivacyInfo.xcprivacy`), permissions and capabilities as items of the project ("Permissions and capabilities"), and the app icon for both watches from one item, as MAUI's `MauiIcon`:
  `<WatchiousAppIcon Include="Resources/AppIcon/appicon.svg" BackgroundColor="#512BD4" />`, with `ForegroundSize`,
  `ForegroundTintColor` and `BackgroundFile` ("App icon" in `Kebechet.Watchious.Sdk`'s README), which is also Wear OS's splash screen
  and, as a one-color shape, the icon of its notifications.
  It is an MSBuild SDK, like Uno's
  `Uno.Sdk`, rather than a `UseWatchious` property, because the watchOS target framework has to exist before
  NuGet restore runs. The SDK adds the `Kebechet.Watchious.*` packages of its own version itself, so `<version>`, the
  version of `Kebechet.Watchious.Sdk`, is the one number to change to update Watchious in an app (⚠️ plus, with
  Central Package Management, the `Kebechet.Watchious.*` entries in `Directory.Packages.props`, and in an iPhone app
  that embeds the watch app, its companion `Import`'s `Version`: [Updating Watchious](#updating-watchious)), and `WatchiousProgram.CreateWatchiousApp()` creates
  the app (the `WatchiousAppFactory` property can name another method).
- **Template:** `dotnet new install Kebechet.Watchious.Templates`, then `dotnet new watchious`. The app names
  `Kebechet.Watchious.Sdk` of the template's own version, which the pack writes into the template package
  (`Watchious.Templates.csproj`); `--sdk-version <version>` names another.
  ⚠️ **Installed from the repository's folder** (`dotnet new install src/Watchious.Templates/content/watchious`), the
  template has no version of its own: pass `--sdk-version <version>`, or the app names
  `Kebechet.Watchious.Sdk/WATCHIOUS_SDK_VERSION_VALUE` and its restore fails with `MSB4236`.
- **Build and run:** `dotnet build -t:Run -f net10.0-watchos` builds the watch app with no manual Xcode step
  and starts it in the watchOS simulator, as [`dotnet run`](#running-logs-and-quick-changes) does before it shows the log. `-r ios-arm64 -p:WatchiousDevice=<UDID>` installs it on a watch
  ([signing](#signing-for-an-apple-watch)). `-f net10.0-android` works as for any .NET for
  Android app, except that a Debug build carries the whole app in its APK too (`EmbedAssembliesIntoApk`): .NET for
  Android's Fast Deployment fails on the Wear OS emulator (XA0126) and over wireless adb (XAFD7000). Each run
  installs the whole APK; an app that sets `EmbedAssembliesIntoApk` to `false` gets Fast Deployment back on a device
  where it works. To keep that APK small, a Debug run (`-t:Run`, `-t:Install` or `dotnet run`) asks the watch for its
  processor type and builds only that one: 54 MB instead of 124 MB for the Counter sample. Every other build, `dotnet publish`
  included, has all three (`android-arm`, `android-arm64` and `android-x64`), and so does a run of an app that sets
  `RuntimeIdentifiers` itself. With several devices and none picked, a run doesn't know the watch, builds all three and says
  so. These commands use the template's `net10.0-*` frameworks; an app on [.NET 11](#net-11) says `net11.0-*`.
  - An Apple Watch is reached over a Wi-Fi tunnel that drops while the watch sleeps. Run waits for the watch,
    keeps the tunnel up during the install, and tries install and launch again while the watch can't be reached
    (up to 5 times, 10 s apart), so a dozing watch only needs a wake-up. Signing and provisioning errors fail at
    once. ⚠️ The app starts in the background, suspended, when the watch's screen is off, and runs once the user
    raises the wrist. Even with the screen on, watchOS doesn't bring an app started from the Mac to the front: open
    it on the watch.
  - .NET has no watchOS target, so the SDK builds a `net*-watchos` project with .NET for iOS (NativeAOT),
    relabels the native code for watchOS and links it into the SwiftUI host. C# gets Microsoft's bindings for
    Apple's frameworks that way, while NuGet still treats the project as `net*-watchos`.
  - **From Windows:** set `WatchiousRemoteMac=user@host` and the watchOS target builds on that Mac over ssh,
    like MAUI's "Pair to Mac", and the app comes back. Windows needs no iOS workload for it. The Mac gets the folder
    of the nearest `Directory.Build.props` above the project (else a `nuget.config`, then a `global.json`), or of a
    `Directory.Packages.props` further up; `WatchiousRemoteSourceRoot` sets another. The first build sends all of it, and each
    later one only the files whose size or time changed; the build says how many. `dotnet build -t:Rebuild` sends all of them
    again, such as after somebody changed the copy on the Mac. ⚠️ From Git Bash, set
    `MSYS_NO_PATHCONV=1` when a property holds a path on the Mac (such as `CodesignProvision=/Users/...`), or Git Bash
    turns it into a Windows path. ⚠️ The Mac builds from the project's files, and of the properties given with `-p:` it
    gets only the ones [`WATCHIOUS019`](docs/troubleshooting.md#watchious019) lists; the build warns about any other.
  - ⚠️ **[Tested .NET for iOS versions](#supported-versions).** The watch app starts .NET for iOS through internal functions (see
    "watchOS runtime" under Design decisions). A version without one of them fails the build with `WATCHIOUS003`, and one
    that has them all but wasn't tested gives the warning `WATCHIOUS003`: start the app before you release it, or go back to the tested one
    of .NET 10 with `dotnet workload update --version 10.0.404`. A canary CI job
    (`.github/workflows/watchos-canary.yml`) builds and starts the watch sample on each new .NET for iOS version
    and with the newest Xcode, betas included, and opens a pull request that adds a version that passed to the list
    (`WatchiousTestedIOSSdkVersions`). Its badge at the top turns red when a newer
    .NET release, the next preview included, breaks the start-up, even while the tested versions still work; the run
    shows which version it was. A .NET for iOS older than 27.0, which .NET SDK 11.0.100 uses for `net10.0-watchos` at first, fails
    with `WATCHIOUS011` instead (the SDK's README says what to do).
- <a id="net-11"></a>**.NET 11:** `dotnet new watchious --framework net11.0` makes the app; an existing one says `net11.0`
  instead of `net10.0` everywhere in its project. CI builds and tests the packages with both. For watchOS nothing changes
  but the .NET for iOS version above. On Wear OS two things do:
  - **The runtime.** `net10.0-android` runs on Mono and `net11.0-android` on CoreCLR. Neither the app nor Watchious can
    choose: the .NET 11 SDK refuses Mono on Android (`NETSDK1242`). The Counter sample's Release build on the Wear OS 5
    emulator:

    | | .NET 10 (Mono) | .NET 11 (CoreCLR) |
    |---|---|---|
    | Cold start | 0.6 s | 0.6 s |
    | Memory (PSS) | 84 MB | 115 MB |
    | Code for one processor type and the rest, as the watch downloads them | 14 MB | 17 MB |

    ⚠️ **On a 64-bit watch with an older processor, .NET 11 starts far more slowly for now.** .NET 11.0 ignores all the code that was
    compiled ahead of time when the processor lacks the "LSE atomics" (such as a Cortex-A53), and compiles it on the watch at every start,
    without a word in the log (https://github.com/dotnet/runtime/issues/137348). A phone started 2.3 times as slowly as with .NET 10
    (https://github.com/dotnet/android/issues/13848). The fix is merged for a .NET 11 update (https://github.com/dotnet/runtime/pull/138926). To see whether a watch is affected, look for
    `atomics` in `adb shell grep -m1 Features /proc/cpuinfo`, and at `adb shell getprop ro.product.cpu.abi`: only `arm64-v8a` is. Until
    the update is out, .NET 10 is the better choice for such watches.

    ⚠️ CoreCLR passed on the Wear OS 5 and 7 emulators only (every page of the sample, sensors, exceptions in Java
    callbacks, a workout that survives the end of its process, notifications and background tasks with the app closed), not
    yet on a watch.
  - **Android 17.** `net11.0-android` targets API level 37, and Wear OS 7 (Android 17) then applies
    [its rules for such apps](https://developer.android.com/about/versions/17/behavior-changes-17). The minimum stays
    Wear OS 3.
    - ⚠️ **A connection to a computer or device in the local network hangs until its timeout**, with no error that names
      the reason, unless the app has the permission `ACCESS_LOCAL_NETWORK`. Also from the emulator to `10.0.2.2`.
      Declare it in `Platforms/WearOS/AndroidManifest.xml`
      (`<uses-permission android:name="android.permission.ACCESS_LOCAL_NETWORK" />`) and ask the user for it, for example
      in `MainActivity` with `RequestPermissions(["android.permission.ACCESS_LOCAL_NETWORK"], 0)`. The internet needs no
      permission, and neither do the inspector and live mode, which reach the computer through adb.
    - An app that plays sound itself is silent in the background unless a foreground service runs that was started while
      the app was open, as a workout's is. `ITextToSpeech` isn't affected: the watch's speech engine plays the sound.
  - `-p:Device=` also takes the name of an emulator, and starts the emulator if it isn't running.
  - `-p:WatchiousShowTile=` and `-p:WatchiousShowComplication=` with `-t:Run` show the app's Tile or its complication on the watch
    ([how](docs/system-integration.md#working-on-complications-and-cards)).
- **Release:** from CI pipelines, like a MAUI app: `dotnet publish -f net10.0-android` gives the Play Store
  bundle, and `dotnet build -f net10.0-watchos -r ios-arm64 -p:BuildIpa=true` on a macOS runner gives the
  App Store `.ipa`, inside the watch-only container Apple requires (`WatchiousContainerProvision` is the
  container's profile). [Two workflows to copy](docs/shipping.md#from-ci) do both on GitHub, sign with secrets, and upload to
  Google Play and TestFlight. A Wear OS release build runs R8, which drops the
  Java code the app never calls (the sample's code shrinks from 52 MB to 13 MB); an app that sets `AndroidLinkTool`
  itself keeps its own choice. On .NET 10 the SDK also tells .NET for Android which methods of Blazor and Watchious to compile
  ahead of time, and Android which of the app's Java code ([the start-up profiles](#start-up-profile)). [Shipping to the stores](docs/shipping.md) has the rest: signing, version numbers, what each store asks
  for, and crash reports with method names. [The Wear OS quality checklist](docs/wear-os-quality.md) says which of Google's rules
  Watchious takes care of.
- The repository itself still builds with .NET 10 (`net10.0-*`) until .NET 11 is installed on its
  development machines. The Wear OS libraries come from Gradle first: `./gradlew assembleRelease` in
  `platforms/WearOS` (with JDK 17 or later) also writes the POMs and binding jars the .NET projects read
  (`pack.sh` runs it only for the modules the packages are built from: `:host`, `:messaging`, `:health`, and `:live`,
  the Wear OS live host Kebechet.Watchious.Sdk ships, which gets the package version as its versionName).
- **Companion apps:** a watch app can ship inside a .NET iPhone app (for example a MAUI app), which
  WatchConnectivity needs: iOS connects the two only when the watch app came inside the iPhone app (tried on a real
  watch). The iPhone project imports `build/Watchious.Sdk.Companion.targets` from the Kebechet.Watchious.Sdk package,
  `<Import Project="..\build\Watchious.Sdk.Companion.targets" Sdk="Kebechet.Watchious.Sdk" Version="<version>" />`,
  and names the watch project:
  `<WatchiousWatchApp Include="..\MyWatch\MyWatch.csproj" />`. The
  iPhone build then builds the watch app for the same device or simulator, as its companion
  (`WatchiousCompanionAppBundleIdentifier`, which also works on its own), and puts it into the app's `Watch/` folder
  before signing it. The watch app is signed with the iPhone app's certificate and a
  [profile](#signing-for-an-apple-watch) of the same kind, or the one that the item's `CodesignProvision` names. It gets the iPhone
  app's version, too, since App Store Connect wants the same in both; the watch project's own version is then only for Wear OS.
  `samples/Watchious.Samples.Phone` does this, and [Shipping to the stores](docs/shipping.md#with-an-iphone-app) has the steps of
  a release. It needs a Mac. The watch app's bundle identifier
  must start with the iPhone app's (the same `ApplicationId` in both projects does that), and the watch project is
  built only through the iPhone project, not also in parallel in the same solution build. .NET for iOS plans an item of its own for .NET 12,
  `AdditionalWatchOSApp` (https://github.com/dotnet/macios/pull/27284). It is for a watch app from Xcode and doesn't build C#, so a
  Watchious app stays a `WatchiousWatchApp`. An iPhone app uses one of the two, not both.
  ⚠️ The `Import`'s `Version` must be the watch project's Kebechet.Watchious.Sdk version, and an update changes both:
  one build resolves an SDK only once, so the watch app inside the iPhone app is built with the `Import`'s version,
  with only a warning ([`WATCHIOUS022`](docs/troubleshooting.md#watchious022), and MSBuild's `MSB4240`).

| Package | MAUI equivalent | Contents |
|---|---|---|
| `Kebechet.Watchious.Controls` | `Microsoft.Maui.Controls` | Razor controls, navigation, app builder |
| `Kebechet.Watchious.Core` | `Microsoft.Maui.Core` | Renderer and UI-change protocol |
| `Kebechet.Watchious.Hosts.WearOS`, `Kebechet.Watchious.Hosts.watchOS` | the platform parts of `Microsoft.Maui.Controls` | The native hosts; the SDK adds them |
| `Kebechet.Watchious.Essentials` | `Microsoft.Maui.Essentials` | The common watch APIs as services; the hosts add the platform implementations |
| `Kebechet.Watchious.Messaging` | none (closest: [Plugin.Maui.WearableMessaging](https://github.com/Clinical-Support-Systems/Plugin.Maui.WearableMessaging) on the phone) | Phone ↔ watch messaging, wire-compatible with that plugin. Optional. |
| `Kebechet.Watchious.Health` | [`Kebechet.Maui.Health`](https://github.com/Kebechet/Maui.Health) (not part of MAUI itself) | Permissions, live workouts with heart rate, calories, distance, pace, route, laps and goals, the heart rate without a workout, today's steps, and on an Apple Watch the records in Health (HealthKit / Health Services), with its names and its types (`Kebechet.Types.Health`). Optional. |
| `Kebechet.Watchious.Push` | none | Push notifications from a server (Apple's push service / Firebase Cloud Messaging). Optional. |
| `Kebechet.Watchious.Glance` | none | [Complications](docs/system-integration.md#complications) for the watch faces of both watches, and [cards](docs/system-integration.md#cards) for Wear OS's Tiles and the Apple Watch's Smart Stack, from C#, and [controls](docs/system-integration.md#controls-in-the-control-center) for the Apple Watch's Control Center. And [a watch face](docs/system-integration.md#a-watch-face-for-wear-os) for Wear OS. Optional. |
| `Kebechet.Watchious.ActivityRecognition` | none | [What the user is doing](#what-the-user-is-doing): standing still, walking, running, cycling or in a vehicle (Core Motion / Google Play services). Optional. |
| `Kebechet.Watchious.Audio` | none | [Sounds and recording](#sounds-and-recording), in the shape of Plugin.Maui.Audio (`AVAudioPlayer`, `AVAudioRecorder` / `MediaPlayer`, `MediaRecorder`). Optional. |
| `Kebechet.Watchious.Media` | none (closest: `CommunityToolkit.Maui.MediaElement`) | [Music and podcasts](#music-and-podcasts) with the screen off, a queue, and the watch's media controls (`AVQueuePlayer` / Media3's `ExoPlayer`). Optional. |
| `Kebechet.Watchious.FoundationModels` | none | [Apple's own model](docs/ai.md#apples-own-model) on Private Cloud Compute as an `IChatClient`, for the Apple Watch. Optional. |
| `Kebechet.Watchious.InAppBilling` | none (in its shape: [`Kebechet.Maui.RevenueCat.InAppBilling`](https://github.com/Kebechet/Maui.RevenueCat.InAppBilling)) | [Purchases and subscriptions](#purchases-and-subscriptions) (StoreKit 2 / Google Play's Billing Library). Optional. |
| `Kebechet.Watchious.Authentication` | none (`IAppleSignInAuthenticator` is in `Microsoft.Maui.Essentials`) | [Accounts of Apple and Google](#accounts-of-apple-and-google): Sign in with Apple, and saved passwords, passkeys and Google accounts (AuthenticationServices / Android's Credential Manager). Optional. |
| `Kebechet.Watchious.AppIntents` | none | [Siri and Shortcuts](docs/system-integration.md#siri-and-shortcuts): an Apple Watch runs the app's C# as App Intents. Optional. |
| `Kebechet.Watchious.Bluetooth` | none | [Bluetooth LE devices](#bluetooth-devices), such as heart rate straps (Core Bluetooth / Android's Bluetooth). Optional. |
| `Kebechet.Watchious.Maps` | none (`IGeocoding` and `IMap` are in `Microsoft.Maui.Essentials`) | [Places](#places): the address of a position, the position of an address, and the watch's map app (MapKit / Android's `Geocoder`). Optional. |
| `Kebechet.Watchious.Controls.Maps` | `Microsoft.Maui.Controls.Maps` | [A map](#maps) with pins, lines and the user (MapKit / Google Maps). Optional. |
| `Kebechet.Watchious.Garmin` | none | [A Garmin watch](docs/setup-garmin.md) shows the app, which runs in the phone's app. For the phone's project. Optional. |
| `Kebechet.Watchious.Preview` | none | The desktop preview, the live inspector and live mode's server |
| `Kebechet.Watchious.Testing` | none | [Tests of an app's screens](#testing-an-app) without a watch. For the test project. |
| `Kebechet.Watchious.Sdk` | the `maui` workload | `<Project Sdk="Kebechet.Watchious.Sdk/<version>">`: the `net*-watchos` target, building, running, remote Mac builds and App Store packaging, live mode's hosts (`-t:WatchiousLive`) and pictures for the stores (`-t:WatchiousScreenshots`) |
| `Kebechet.Watchious.Templates` | `Microsoft.Maui.Templates` | `dotnet new watchious` |

Versions stay at `0.x.x` until the API is stable ([what that means for an app](#support)).

### Signing for an Apple Watch

A real Apple Watch installs an app only with a certificate and a provisioning profile, a file from Apple that says which app
may run on which watches with which capabilities. [Setting up an Apple Watch app](docs/setup-watchos.md#a-real-apple-watch) has the
steps before it: the account, pairing and Developer Mode. When the project names neither, the build looks on the Mac for a pair that
the watch would accept, and says which one it took. The simulator needs none of this.

```bash
dotnet run -f net10.0-watchos -r ios-arm64 --device <UDID>                                          # with what the Mac has
dotnet run -f net10.0-watchos -r ios-arm64 --device <UDID> -p:WatchiousAutomaticProvisioning=true   # Xcode makes what is missing
```

- **What the build takes:** a development profile that isn't expired, is for the app, has the watch, allows what the app's
  entitlements ask for, and is for a certificate on the Mac. One for exactly this app comes before one whose App ID ends with
  `*`, and a newer one before an older one. When none fits, `WATCHIOUS020` says what the closest ones lack.
- **`WatchiousAutomaticProvisioning=true`** lets Xcode make what is missing, as it does for an Xcode project. ⚠️ It changes your
  Apple developer account: it adds an App ID with the app's capabilities, registers the watch, and makes a certificate and a
  profile. It runs only when nothing on the Mac fits.
  - Xcode uses the Apple account that is signed in on the Mac (Settings > Apple Accounts). A CI machine, or a Mac that you reach only
    over ssh, can use an App Store Connect API key instead: `WatchiousAppStoreConnectKeyPath` (the `.p8` file on the Mac),
    `WatchiousAppStoreConnectKeyId` and `WatchiousAppStoreConnectIssuerId`.
  - With certificates of several teams on the Mac, or none yet, `WatchiousDevelopmentTeam` names the team.
- **To choose yourself**, set MAUI's `CodesignKey` (a certificate's name or SHA-1) and `CodesignProvision` (a profile's file,
  UUID or name). `Automatic` is the same as leaving them out.
- **An App Store package** (`BuildIpa`) takes App Store profiles the same way, for the watch app and for the iPhone stub around it
  (`WatchiousContainerProvision`). Xcode doesn't make these.
- **An extension** with the app's [complications and cards](docs/system-integration.md#complications) or [widgets of its
  own](docs/system-integration.md#a-widget-of-your-own-on-an-apple-watch) has a profile of its own, for its own App ID. The build looks for it
  the same way, or takes the one that `WatchiousGlanceProvision` or `WatchiousExtensionProvision` names.
- **From Windows** the Mac chooses, so nothing changes. ⚠️ The Mac's keychain is locked for a login over ssh: set
  `WatchiousRemoteBeforeBuild` to a command that unlocks it, such as a script on the Mac with `security unlock-keychain`.

### Testing the hosts

C# sends the same patches to every host, and each host applies them with its own code: `UiTree.kt`, `UiTree.swift`, the preview's
`preview.js`, and `HostTree` in the C# tests. The files in `tests/golden` hold such patches and the tree a host must have after
them: each control with every attribute it has, moved rows, pushed and popped pages, and batches a host must refuse. Every host
replays the same files:

| Host | Command | Where |
| --- | --- | --- |
| C# and the preview | `dotnet test --project tests/Watchious.Core.Tests/Watchious.Core.Tests.csproj` | anywhere |
| Wear OS | `./gradlew :host:testDebugUnitTest` in `platforms/WearOS` | anywhere, without an emulator |
| watchOS | `.github/scripts/watchos-golden.sh <work folder>` | a Mac with Xcode; draws in the watch simulator |

They also check that a host reads each attribute on the control that sends it, by drawing the files (on Wear OS with
Robolectric).

`./gradlew lintRelease` in `platforms/WearOS` finds calls in the Wear OS code that Android 11 (Wear OS 3) doesn't have. The compiler lets
them through, and on such a watch they crash.

The C# tests also record what each page of the Counter sample and of the template's app sends, in `artifacts/sample-pages`. After them, both
hosts can scroll through these pages with the largest text of the watch's settings and look for what a user couldn't read or touch:

- The Wear OS tests do it on a small and a large watch. They fail when a control takes touches on less than 48x48 dp (where it is drawn in
  its full size, and not smaller at the edge of a `List`) or stands too close to
  another one, a text is smaller than 12 dp, cut off or broken within a word, or something can't be brought onto the round screen as a whole. The
  pictures of all pages are in `artifacts/sample-pictures` afterwards, and in CI in the artifact `sample-pages-wearos`.
- `.github/scripts/watchos-golden.sh <work folder> --pages` does it on the smallest Apple Watch, with Bold Text. It fails when a text is cut off,
  broken within a word without a hyphen, lies on another one or can't be brought onto the screen below the clock. The pictures are in `pages` in
  the work folder, and in CI in the artifact `sample-pages-watchos`.

A new control, attribute or event needs a place in `Pages/GoldenControlPage.razor` of the C# tests, which
`HostCoverageTests` asks for. When the patches change on purpose, write the files again and look at the difference: next to each
batch they say in words what is in it. A new control also needs an example for the [reference site](#reference-site).

```bash
WATCHIOUS_UPDATE_GOLDEN=1 dotnet test --project tests/Watchious.Core.Tests/Watchious.Core.Tests.csproj -- --filter-class "*.GoldenTests"
```

The two hosts' tests also compare what they draw with the pictures in `tests/screenshots`, one for each control: on a small and
a large watch, and with the largest text of the watch's settings. A test that fails writes the new picture and one with the
differences in red to `platforms/WearOS/host/build/screenshots`, or to `screenshots` in the script's work folder. In CI they
are in the artifacts `wear-host-test-report` and `watchos-host-screenshots`, so a watchOS picture can be replaced without a Mac.
When the watchOS app crashes or hangs while it draws, the log says at which file, and the crash report or what the app's threads do is in
`unfinished` in the work folder, in CI in the artifact `watchos-host-unfinished` or, for the pages, `sample-pages-watchos-unfinished`.
When a control should look different now, write the pictures again, look at them, and commit them:

```bash
cd platforms/WearOS && WATCHIOUS_UPDATE_SCREENSHOTS=1 ./gradlew :host:testDebugUnitTest --tests '*ScreenshotTest*'
WATCHIOUS_UPDATE_SCREENSHOTS=1 .github/scripts/watchos-golden.sh <work folder>   # with the watchOS version in the script
```

What needs a finger or the crown is tested in the watch simulator, with XCTest and the Counter sample's Debug build: whether a row of a
`List` shows its actions, a row of buttons scrolls to the side, a control hears a long press, and the crown scrolls the page.

```bash
dotnet build samples/Watchious.Samples.Counter.App/Watchious.Samples.Counter.App.csproj -f net10.0-watchos
.github/scripts/watchos-touches.sh samples/Watchious.Samples.Counter.App/bin/Debug/net10.0-watchos/iossimulator-arm64/*.app <work folder>
```

The tests are in `platforms/watchOS/Tests/Touches`. The work folder has pictures of each one, and a film of one that failed.

### <a id="reference-site"></a>The reference site

[kebechet.github.io/Watchious](https://kebechet.github.io/Watchious/) is of the newest version. [DocFX](https://dotnet.github.io/docfx/) makes a
page for each public type out of the packages, and `.github/scripts/reference-site.py` adds what is about a watch:

- **A control's page** has its example, `tests/Watchious.Core.Tests/Examples/<control>Example.razor`: a short page that an app could have. The
  C# tests compile and record it, and both hosts draw it when they look through the sample's pages (above), so the pictures are never old.
- **What a control or a service is on each watch** comes from the tables under [Controls](#controls) and [Watch APIs](#watch-apis), and from
  `docs/reference/services.md` for the services of the other packages.

`ReferenceSiteTests` fails when a control or a service has none of it. Each pull request makes the whole site, in the artifact `reference-site`,
and "Publish" puts it online. On your computer, with the packages of `pack.sh` and the pictures from CI (`example-pictures-wearos` and
`example-pictures-watchos` in one folder):

```bash
(cd docs/reference && dotnet tool restore)
python3 .github/scripts/reference-site.py artifacts/packages <pictures folder> <work folder>
```

### <a id="start-up-profile"></a>The start-up profiles

A Wear OS app is C# and Java code (Compose, Google's libraries and the host), and a watch starts it faster the less of both it has to
compile or interpret. Two profiles say what to compile before the first start. For the Counter sample on the Wear OS 5 emulator they cut the
processor time of a start from 957 ms to 376 ms, Android's own compiler included.

**C#.** Mono, the runtime of `net10.0-android`, compiles an app ahead of time only where a profile says so, and the rest on the watch, at
every start. .NET for Android's own profile knows neither Blazor nor Watchious, so the SDK adds
`src/Watchious.Sdk/build/Watchious.aotprofile`. What it does for the Counter sample's Release build on the Wear OS 5 emulator
(29 December 2026, the median of 24 cold starts each):

| Compiled ahead of time | Processor time of the app's own threads, up to 4 s after the first frame | APK for one processor type |
| --- | ---: | ---: |
| Nothing (`RunAOTCompilation=false`) | 3,660 ms | 24.0 MB |
| .NET's profile (`WatchiousUseAotProfile=false`) | 2,566 ms | 30.9 MB |
| .NET's and Watchious's profiles, the default | 835 ms | 33.2 MB |
| Everything (`AndroidEnableProfiledAot=false`) | 1,482 ms | 51.2 MB |

An app can add a profile of its own methods with `<AndroidAotProfile Include="my.aotprofile" />`. `net11.0-android` runs on CoreCLR,
which compiles the whole app ahead of time and takes no such profile.

`AotProfileTests` fails when too many types in the profile are gone. Record it again then, and after larger changes of the
renderer or the Wear OS host, on an emulator:

```bash
ANDROID_SERIAL=emulator-5554 python3 .github/scripts/record-aot-profile.py <work folder>
```

**Java.** Android only verifies the code of an app when it installs it, and interprets it at first, unless the app has a
[Baseline Profile](https://developer.android.com/topic/performance/baselineprofiles/overview). Google's libraries bring the rules for one,
which .NET for Android drops. The SDK (`Watchious.Sdk.BaselineProfile.targets`) collects them in a Release build, together with
the host's (`platforms/WearOS/host/src/main/baseline-prof.txt`) and those for .NET's own Java classes
(`src/Watchious.Sdk/build/Watchious.baseline-prof.txt`), compiles them with `profgen` from the Android command-line tools, and puts them into the app
bundle. A library of an app that has a `baseline-prof.txt` in its `.aar` is included.

⚠️ Google Play has Android compile them at the installation. An APK installed with adb is only verified: AndroidX's ProfileInstaller then
hands the profile over some seconds after the first start, and Android uses it when the watch is idle on its charger. To have it at once:

```bash
adb shell am broadcast -a androidx.profileinstaller.action.INSTALL_PROFILE <package>/androidx.profileinstaller.ProfileInstallReceiver   # result=1
adb shell am force-stop <package>
adb shell cmd package compile -m speed-profile -f <package>
adb shell dumpsys package dexopt | grep -A3 <package>                                                                               # status=speed-profile
```

### Testing the watch APIs

`tests/Watchious.Device.Tests` is an app that runs tests of the C# for the watch's own APIs: the screen's size, preferences,
secure storage, notifications, sensors, the extra buttons, the app's lifecycle and the dimmed screen, health, phone messages,
text to speech, Apple's frameworks through .NET for iOS's bindings, a SQLite database, and what happens without a permission.
`run-device-tests.py` starts it on a Wear OS emulator or in the watchOS simulator, stops and starts it once more, and prints the
results:

```bash
dotnet build tests/Watchious.Device.Tests -f net10.0-android -c Release -r android-x64
python3 .github/scripts/run-device-tests.py wearos <logs folder> tests/Watchious.Device.Tests/bin/Release/net10.0-android/android-x64/*-Signed.apk

# On a Mac
dotnet build tests/Watchious.Device.Tests -f net10.0-watchos -c Release
python3 .github/scripts/run-device-tests.py watchos <logs folder> tests/Watchious.Device.Tests/bin/Release/net10.0-watchos/iossimulator-arm64/*.app
```

Every public method of a class that `TestsPage.razor` adds is a test, with xUnit's `Assert`. What a test needs from the watch
itself is in `Watch` and `FakePhone`, once for each platform. On Wear OS the app is also a silent speech engine
(`FakeSpeechEngine`), as no emulator has one, and the script makes it the watch's until the tests end. The simulator has no motion sensors and can't leave or dim an app,
so there Swift code of the app (`Tests.swift`) tells the host what watchOS would. A test that a watch can't run says so and is
skipped: in the simulator a workout is one of them, as only a tap can allow the app to use HealthKit.

### Size, start-up and memory

CI measures three things of every pull request and fails when one is over its limit in `tests/budgets.json`. The run's summary lists them all:

| Measured | How |
| --- | --- |
| Download | What a watch with an Arm64 processor gets of the template's app with all packages: `app-size.py <app.aab or app.ipa>` |
| Start | The median of ten cold starts until the first page is drawn. Wear OS: "Fully drawn" in logcat, of the Release APKs (`start-wear-apks.py`). watchOS: the signpost "First screen", of a Release build in the simulator, as a multiple of the start of a plain SwiftUI app (`.github/start-reference`) that takes turns with it (`measure-watch-app.py start <app>`) |
| Memory | After all of the app's pages on Wear OS, after 30 taps and ten pages on watchOS (`measure-watch-app.py memory <Debug app>`) |

The scripts are in `.github/scripts` and work with any emulator or simulator that runs. A start in CI isn't the start on a watch: only compare it
with other runs in CI, and with the same processor, which the run's summary names. For Wear OS the slowest machine takes up to 1.5 times as long
as the usual one, so the limits of a start stop only a change that makes it much slower. The Macs differ even more, which is why the start on
watchOS is a multiple, which differs much less from one Mac to another.

⚠️ When a change is worth more than its limit, raise the limit in the same pull request and write the reason next to it. When a value got
clearly better, lower the limit, so that it stays that way.

The signpost is in every app. To see it on a real Apple Watch, record the start with Instruments (Product > Profile in Xcode, "Points of Interest").

### Using the sample on a watch

`tests/Watchious.EndToEnd.Tests` uses the Counter sample as its user does, with `Kebechet.Watchious.Testing`: the same tests without a
watch, on a Wear OS emulator and in the watchOS simulator. The two need the sample's Debug build:

```bash
dotnet test --project tests/Watchious.EndToEnd.Tests

dotnet build samples/Watchious.Samples.Counter.App -t:Run -f net10.0-android
WATCHIOUS_TEST_WATCH=wearos dotnet test --project tests/Watchious.EndToEnd.Tests

# On a Mac
dotnet build samples/Watchious.Samples.Counter.App -t:Run -f net10.0-watchos
WATCHIOUS_TEST_WATCH=watchos dotnet test --project tests/Watchious.EndToEnd.Tests
```

## Publishing

All packages always go out together, at the one version in `Directory.Build.props` (`<Version>`), and only by hand:

1. In one pull request, bump `<Version>` in `Directory.Build.props`, give "Unreleased" in [CHANGELOG.md](CHANGELOG.md) that version as
   its name, and move the rules in `src/Watchious.SourceGenerators/AnalyzerReleases.Unshipped.md` to a new `## Release <version>` in
   `AnalyzerReleases.Shipped.md` (without `-preview.1`). Merge it to `main`.
2. In GitHub Actions, run the **Publish** workflow (`.github/workflows/publish.yml`) on `main`.
3. The next pull request that adds "Unreleased" to the changelog also writes the released version into `<WatchiousNewestRelease>` in
   `Directory.Build.targets` and deletes every `src/*/CompatibilitySuppressions.xml`.

`ReleaseTests` fails when a step is forgotten, and says which.

The workflow then:

- refuses to run from any other branch, and refuses the version when the tag `v<version>` exists or nuget.org already
  has any `Kebechet.Watchious.*` package at it (a re-run of a run that passed this check skips it, see below), or when
  `CHANGELOG.md` has no section for it;
- packs and tests the packages with the same reusable workflow (`.github/workflows/packages.yml`) as every pull
  request: `pack.sh`, the tests, `check-packages.sh`, and `package-smoke.sh` on Linux (preview, Wear OS Release, live
  mode), once more on Linux without any workload (`--preview`), on Windows, and on macOS (watchOS simulator, watchOS live
  host, and the SwiftUI host's own tests), where `watch-ipa.sh` also builds an App Store package and checks it.
  `start-wear-apks.py` starts the Release APKs on a Wear OS 4 and a Wear OS 7 emulator and opens every page, and
  `run-device-tests.py` runs the device tests there and in the watchOS simulator, as do the end-to-end tests. Nothing is pushed unless all
  of it passes;
- logs in to nuget.org with Trusted Publishing: `NuGet/login` trades the job's GitHub OIDC token for an API key that is
  valid for an hour, so the repository holds no API key;
- tags the commit `v<version>`, right before the first push;
- pushes to nuget.org, each package with its symbol package: the libraries first, then `Kebechet.Watchious.Sdk`, which
  references them at its exact version, then `Kebechet.Watchious.Templates`, which names the SDK;
- pushes the same packages to GitHub Packages;
- waits until nuget.org lists them all, which takes minutes after the pushes (up to 45, or the job fails and a re-run
  finishes it);
- creates the GitHub release `v<version>` on that tag, with the packages, the version's section of `CHANGELOG.md` and generated notes
  (a prerelease for a version with a `-` suffix). nuget.org's release notes of each package lead there;
- puts the [reference site](#reference-site) of this version online. ⚠️ GitHub Pages has to be on for it, once: **GitHub Actions** under
  Settings > Pages > Source. Without it only this last job fails, and a re-run of it finishes the publish.

⚠️ **A pull request that changes something for apps adds it to "Unreleased" in `CHANGELOG.md`**, a breaking change with what the app has to do.

`dotnet pack` compares the public API of each package with the newest release
([package validation](https://learn.microsoft.com/dotnet/fundamentals/apicompat/package-validation/baseline-version-validator)), so
`pack.sh` fails when a public member is gone, has other parameters, or is new in an interface. When the break is wanted, add
`-p:ApiCompatGenerateSuppressionFile=true` to the `dotnet pack` of that project. It writes the break into the project's
`CompatibilitySuppressions.xml`, which belongs into the pull request next to the line in the changelog.

⚠️ **Package ids and versions are permanent on nuget.org.** A pushed version can be unlisted, never deleted or
replaced, so a fix always goes out as a new version. Earlier versions stay as they are: they are not deprecated or
unlisted when a new one ships.

⚠️ **Once, before the first publish, nuget.org needs a Trusted Publishing policy** (user menu → Trusted Publishing)
with repository owner `Kebechet`, repository `Watchious`, workflow file `publish.yml` and no environment, whose scope
allows new packages, as a release can bring some. Renaming `publish.yml` breaks publishing until the policy
names the new file.

⚠️ **If a publish stops halfway** (some packages pushed, then an error), **re-run that run, don't start a new one.**
**Re-run failed jobs** pushes the rest, symbol packages included, from the packages the run already tested: every push
skips a version that is already there. **Re-run all jobs** works too; it packs and tests the same commit again first. A new run of that version
is refused from the first push on, because it would pack the current `main` next to the packages already pushed, and
those can never be replaced. That refusal comes from the tag `v<version>`, which the run creates right before its first
push: nuget.org lists a pushed package only minutes later, once it has validated and indexed it. If a re-run can't get
past the error, fix it and bump the version.

`.github/workflows/build.yml` runs the same reusable workflow on every pull request, whatever its base branch, and on
every push to `main`, with the throwaway version `0.0.0-ci.<run number>`. The run keeps the packages as its `packages`
artifact. `codeql.yml` looks for security problems in the C#, the Kotlin and the workflows, and Dependabot
(`.github/dependabot.yml`) opens weekly pull requests for newer NuGet packages, Gradle libraries and actions; its comments say
which versions are updated by hand.

## Design decisions

| Topic | Decision |
|---|---|
| Purpose | An open-source framework for other developers |
| Guiding rule | Copy the MAUI way of doing things wherever it fits a watch |
| Where C# runs | On the watch on both platforms. No phone proxy, except for Garmin watches, which can't run it ([why](docs/setup-garmin.md)). |
| UI language | Razor only (no XAML) |
| Wear OS native layer | Compose for Wear OS host written in Kotlin |
| Android libraries | The host and the optional packages take AndroidX, Compose, Kotlin and Play Services from Microsoft's NuGet bindings (`Xamarin.AndroidX.*`, `Xamarin.GooglePlayServices.*`), like a MAUI app. NuGet then keeps one copy of each library, shared with any other package the app adds; bundling the jars inside Watchious's own packages made the app's build fail with duplicate classes as soon as a second package brought the same library. The few libraries Microsoft doesn't publish (Wear Compose Material3, Health Services 1.1) come from Google's Maven repository (`AndroidMavenLibrary`), and .NET for Android's Java dependency verification fails the build when a dependency has no package. |
| Target versions | .NET 10 and 11 ([what differs](#net-11), [all versions](#supported-versions)). Minimum Wear OS 3 (Android API 30), built for 32-bit and 64-bit ARM: Samsung's Galaxy Watches run 32-bit Android even on 64-bit chips, and .NET builds 64-bit only by default. Minimum watchOS 27: below it the App Store requires an `arm64_32` slice (ITMS-90733), which NativeAOT cannot build. |
| Target frameworks | Wear OS uses the standard `net11.0-android`, so the .NET for Android build, debugger and Android NuGet packages keep working. A custom `net11.0-wearos` would lose all of them. watchOS gets Watchious's own `net11.0-watchos`, because .NET has none and there are no watchOS packages to lose. |
| Naming | Watchious's own folders, projects and packages say `WearOS` and `watchOS`, never `Android` or `iOS`. Those names mean the phone, where the messaging code also runs. Like MAUI (`Platforms/iOS`, `DevicePlatform.watchOS`), a platform name on its own keeps Apple's casing (`Watchious.Hosts.watchOS`); inside a longer identifier it is Pascal-cased, as in .NET's `OperatingSystem.IsWatchOS()` (`WatchOSBridge`). Names are lowercase only where the tool requires it: the `net11.0-watchos` target framework, compiler target triples and Gradle project names. |
| Supported Apple Watches | Series 9 / Ultra 2 / SE 3 and newer (`arm64`). No `arm64_32` watches. |
| App startup | MAUI-style `WatchiousApp.CreateBuilder()` with dependency injection |
| Control names | SwiftUI's vocabulary: `VStack`, `Toggle`, `List`, `TextField`... Not MAUI's names, except `Label` for SwiftUI's `Text`, because Razor reserves `<text>`. Every common UI element is wrapped with its common parameters, with SwiftUI's defaults (stacks center their children and leave the spacing to the platform). Placement is MAUI's: `HorizontalOptions` and `VerticalOptions` on every control, with MAUI's rules, instead of an alignment on the stacks. |
| Page settings | MAUI's model: a page inherits `PageBase` (MAUI's `ContentPage`; Blazor's naming for a base class, like `ComponentBase`) and sets its properties, such as `BackgroundColor`, in its code, where the navigation reads them through `IPage`. The app's defaults and its colors come from a theme on the builder (`ConfigureTheme`, read through `ITheme`), as MAUI's come from an implicit page style. A color isn't a control, so it isn't one in the markup either. |
| Toggle label | `Toggle` has a `Text` parameter. Both native toggles carry their own label, which looks native and is read together with the switch by VoiceOver and TalkBack. |
| Events and binding | Blazor style: `OnClick`, `@bind-IsOn` |
| Watch API events | Raised on the platform's thread, as the platform delivers them. A page updates itself through `InvokeAsync`, the normal Blazor pattern; Watchious doesn't move events to the UI thread, so a handler of a frequent sensor can do its work, or skip readings, off the UI thread. |
| App state | Blazor style: state in components with `@bind`, shared logic in services through dependency injection |
| Watch APIs | All common watch APIs wrapped as C# services in dependency injection, unified across the platforms as far as possible, in the style of [`Kebechet.Maui.RevenueCat.InAppBilling`](https://github.com/Kebechet/Maui.RevenueCat.InAppBilling). A feature only one platform has stays in the API and throws on the other. |
| Platform-specific code | C# in `Platforms/WearOS` and `Platforms/watchOS`, like MAUI. Wear OS: Android and AndroidX APIs through .NET for Android. watchOS: Apple's frameworks (HealthKit, Foundation, CoreMotion...) through Microsoft's .NET for iOS bindings, which run on the watch ([what was tried](#apples-and-googles-own-apis)). An analyzer warns about the iPhone APIs among them that a watch lacks, from a table made of Apple's own headers. Watch-only Apple APIs that .NET for iOS lacks get small bindings in Watchious. |
| Health and workouts | A separate, optional `Kebechet.Watchious.Health` package. Its data types (workouts, metrics, routes) live in [`Kebechet.Types.Health`](https://www.nuget.org/packages/Kebechet.Types.Health), which the phone's `Kebechet.Maui.Health` uses too, so a new type goes there, not into Watchious. (The records that it lacks for now, such as sleep, wait in Watchious.Health: https://github.com/Kebechet/Watchious/issues/394.) |
| Styling | Semantic tokens plus a few explicit values. Never CSS. |
| Navigation | Blazor `@page` routes plus source-generated typed helpers: `Navigation.GoToAsync(Routes.Workout(exerciseId: 5))`. A stack of pages, shown with each platform's own navigation and back gestures. |
| Phone ↔ watch messaging | A separate, optional `Kebechet.Watchious.Messaging` package for the watch, **wire-compatible with [Plugin.Maui.WearableMessaging](https://github.com/Clinical-Support-Systems/Plugin.Maui.WearableMessaging)**, so a MAUI phone app uses that plugin unchanged: on Wear OS its `/message` JSON messages, `_requestId`/`_replyToId` replies, `/application_context` data item and `wearable_app` capability; on watchOS plain WatchConnectivity dictionaries with native replies. No Watchious phone package, because the plugin already covers the phone side of both platforms with the same concepts; gaps go upstream. The platforms require that on Wear OS the phone and watch apps share the applicationId and signing key, and that on watchOS the watch app is the iPhone app's companion (https://github.com/Kebechet/Watchious/issues/4). |
| watchOS runtime | NativeAOT, built as .NET for iOS (`ios-arm64`) and relabelled for watchOS. Microsoft's runtime glue (`libxamarin`) is started the way its own `main` starts it, minus the iPhone app. ⚠️ That relies on internal start-up functions of .NET for iOS, which may change between versions, so the build fails when one is missing, warns about a .NET for iOS version it wasn't tested with, and a canary CI job tries each new one. An exact list of versions instead would break every watchOS build with each .NET for iOS update (https://github.com/Kebechet/Watchious/issues/70). A supported start-up API is requested upstream in https://github.com/dotnet/macios/issues/27422. |
| Build | Automatic through `dotnet build`, no manual Xcode step. watchOS builds run on a Mac, or from Windows on a remote Mac like MAUI's "Pair to Mac". Releases come from CI pipelines, like a MAUI app. |
| Debugging | A desktop preview of the same screens (`dotnet run -f net10.0`) and a live inspector of apps running on watches |
| Testing | Watch simulators and emulators first, real watches later |
| Packaging | Mirror MAUI's packages and project template. `Kebechet.Watchious.Sdk` is an MSBuild SDK, like Uno's `Uno.Sdk`. The package ids carry the `Kebechet.` prefix, which is reserved on nuget.org; the projects, assemblies and namespaces stay `Watchious.*`. All packages ship together at one version. |
| Versioning | `0.x.x`. While Watchious is in preview, any version may change or remove API, without compatibility shims; the release notes say how to update. |

## Open questions

1. ✅ **App Store and `arm64`-only watch apps.** Watchious does not support `arm64_32`, so its watch apps
   ship without that architecture. Answered: App Store validation accepts such an app when its minimum is
   watchOS 27, and rejects it below that (ITMS-90733).

## What Watchious is not

- ⚠️ **Not a WebView or HTML renderer.** Neither Wear OS nor watchOS gives apps an embeddable WebView. The build warns about an HTML
  element in a page ([`WATCHIOUS038`](docs/troubleshooting.md#watchious038)).
- ⚠️ **Not a way to run existing Blazor component libraries.** HTML, CSS and JS interop are not
  available. Watchious has its own set of watch controls.

What a watch app can't have yet, or only another way: [Known limitations](#known-limitations). What works today for complications, Tiles,
Smart Stack cards and watch faces: [Outside the app's pages](docs/system-integration.md). Items 13 and 14 of the roadmap below are about them.

## Roadmap

0. ✅ **watchOS runtime research:** C# compiled by NativeAOT, rendering a counter through a SwiftUI host in
   the watchOS simulator and on a real Apple Watch SE 3. The device build, signed and packaged as a
   watch-only app, passes App Store validation.
1. ✅ **Wear OS proof of concept:** the renderer plus a Compose host with `Label`, `Button` and a list,
   running a counter app on the Wear OS emulator and a Galaxy Watch7. The list came later, with step 5.
2. ✅ **SwiftUI host** with the same controls as Wear OS. From now on, each new control is added to both
   hosts together, which `HostCoverageTests` checks.
3. ✅ **Project model:** `Kebechet.Watchious.Sdk`, `dotnet new watchious` and `dotnet build -f net11.0-watchos` on top
   of .NET for iOS, App Store packaging, and remote builds from Windows on a Mac. `dotnet build -t:Run` from
   Windows builds, installs and starts the app on a real Apple Watch SE 3, and `HttpClient` works there: a real
   watch has no sockets (https://developer.apple.com/documentation/technotes/tn3135-low-level-networking-on-watchos),
   but .NET for iOS sends `HttpClient` through URLSession by default. Code that opens its own sockets, such as
   `ClientWebSocket` or `SocketsHttpHandler`, can't work there.
4. ✅ **Patch-based protocol:** after each render, the renderer sends the host only what changed, as one
   binary buffer of patches (create, set attribute or event, set text, insert, remove, move), instead of the
   whole UI tree as JSON (https://github.com/Kebechet/Watchious/issues/2). Both hosts apply them to an
   observable node tree, so SwiftUI and Compose redraw only the changed controls. A counter tap now sends
   29 bytes instead of 569, and adding a row to a 50-row list 243 bytes instead of 13,965. On a Galaxy Watch7,
   50 counter taps grew the app's memory by 8.6 MB instead of 10.9 MB. When a host can't apply a batch, the
   renderer sends it the whole tree again. `dotnet run -c Release --project tests/Watchious.Benchmarks` measures
   the changes of lists with 1,000 and 5,000 rows on the computer, and with `-- sizes` prints their bytes. In a
   [`Virtualize`](#long-lists) only the rows near the screen exist.
5. ✅ **Controls and navigation:** the controls under SwiftUI's names, the rest of the planned controls including
   `List`, and navigation with typed routes. ✅ All controls in the table above, and navigation (`@page` routes,
   `INavigation`, generated `Routes` helpers, native back on both platforms). ✅ System icons for `Image`: a shared set
   as SF Symbols and Material icons, and any other icon of either platform by name.
6. **Watch APIs** (`Kebechet.Watchious.Essentials`): the common watch features as unified C# services, with
   platform C# as the escape hatch. ✅ Haptics, device info, battery, connectivity, preferences, secure storage,
   app lifecycle, always-on (ambient) mode, local notifications, location and sensors. The ones added last (secure
   storage to sensors) work on an Apple Watch SE 3 and on the Wear OS emulator. ✅ Keeping the screen on, app info, the
   file system, the pedometer and text to speech work in the watchOS simulator and the Wear OS emulator (which have no
   step counter, and the emulator no speech engine). On real watches: on an Apple Watch SE 3 the pedometer asks for
   motion access and counts steps, and `KeepScreenOn` keeps the app on screen with the wrist down for 3 minutes; on a
   Galaxy Watch7 the pedometer asks for physical activity and counts steps, and text to speech speaks.
7. ✅ **Messaging** between phone and watch (`Kebechet.Watchious.Messaging`, optional,
   https://github.com/Kebechet/Watchious/issues/4). ✅ A Galaxy Watch7 and a Pixel 6 running the plugin exchange
   messages, answers and the application context both ways, and so do an Apple Watch SE 3 and an iPhone SE, with the
   watch app installed from inside the iPhone app (see "Companion apps").
8. ✅ **Preview host:** the same screens on the desktop, for debugging in Visual Studio
   (`Kebechet.Watchious.Preview`, see "Preview, inspector and live mode").
9. ✅ **Live inspector:** a local page that shows a running watch app's UI tree, updates and events, and can send
   it events (https://github.com/Kebechet/Watchious/issues/5). Works with a real Galaxy Watch7 and a real Apple Watch
   SE 3. The app's side uses plain HTTP requests, which a real Apple Watch allows (it refused the earlier WebSocket).
10. ✅ **Health and workouts** (`Kebechet.Watchious.Health`, optional). A run with live heart rate from the wrist,
    pause, resume and a summary works on a Galaxy Watch7 and an Apple Watch SE 3, and on the Wear OS emulator with
    Health Services' synthetic data. A workout keeps running when the user leaves the app, and on an Apple Watch SE 3
    it comes back after the app was killed.
11. ✅ **Live mode:** the app's C# runs on the computer, where a .NET debugger works, and a host app without .NET
    draws it in the watchOS simulator or the Wear OS emulator, connected like the inspector. Unlike the preview, the
    screens are the real SwiftUI and Compose controls. Kebechet.Watchious.Sdk ships the live hosts, which
    `dotnet build -t:WatchiousLive` starts, also on a real watch: on an Apple Watch signed as the app itself. It talks
    plain HTTP, which a real watch allows too. Works in the Wear OS emulator, the watchOS simulator, on a Galaxy
    Watch7 and on an Apple Watch SE 3 (see "Preview, inspector and live mode"). The idea comes from SwiftDotNet's live
    mode.
12. ✅ **Crown input for values:** the Digital Crown and the Wear OS rotary input change a value, such as a weight
    or a number of reps, not only scroll a list or turn a `Picker`: `DigitalCrownRotation`, on SwiftUI's
    `digitalCrownRotation` and Compose's `onRotaryScrollEvent`, one crown step per value step, clockwise up. Works on
    an Apple Watch SE 3 and on the Wear OS emulator.
13. ✅ **Complications, Tiles and Smart Stack cards.** The system draws these surfaces, not the app, so
    the renderer can't draw them. C# gives the data, and the watch draws it: [complications](docs/system-integration.md#complications)
    on the watch face, and [cards](docs/system-integration.md#cards) as Tiles and in the Smart Stack. One that looks different an app
    writes itself: on Wear OS a Tile in C#, and on an Apple Watch a widget in Swift, whose extension the build compiles, signs and
    puts into the app ([how](docs/system-integration.md)). The Control Center of an Apple Watch has the app's
    [controls](docs/system-integration.md#controls-in-the-control-center) too.
14. ✅ **Watch faces on Wear OS.** Neither platform runs an app's code on a watch face: watchOS doesn't let apps make
    watch faces, and those of Wear OS are XML in the Watch Face Format. An app has [its face](docs/system-integration.md#a-watch-face-for-wear-os)
    as a folder in its project, with its own complications in it. The build makes and checks it, Wear OS 6 and later install it with the app, and
    `IWatchFace` makes it the active one. Works on the emulators of Wear OS 6 and 7.

## Prior art

- [Experimental Mobile Blazor Bindings](https://github.com/dotnet/MobileBlazorBindings): Microsoft's
  experiment that drove Xamarin.Forms controls from Razor components
- [BlazorBindings.Maui](https://github.com/Dreamescaper/BlazorBindings.Maui): its community successor
  for .NET MAUI
- [RazorConsole](https://github.com/RazorConsole/RazorConsole): Razor components rendered to a terminal
- Blazor Server: the same renderer, sending UI changes to a remote client
- [BlazorNative](https://github.com/MarcelRoozekrans/BlazorNative): Blazor components compiled by NativeAOT
  and shown as native Android and iOS views, sent as typed patches through a C interface and laid out by
  Yoga. Phones only. Its patch protocol is the reference for Watchious's
  (https://github.com/Kebechet/Watchious/issues/2).
- [SwiftDotNet](https://github.com/shinyorg/SwiftDotNet): SwiftUI-style views written as C# classes (no
  Razor), shown as native UI on many platforms, among them SwiftUI on Apple Watch and Compose on Wear OS. On
  watchOS it also compiles the C# with NativeAOT for iOS and re-stamps it for watchOS. Its live mode runs the
  C# on the Mac, under a debugger, while a shell app in the watch simulator draws it.
- [Codename One](https://www.codenameone.com/blog/native-apple-watch-and-wear/): Java apps for Apple Watch
  and Wear OS from one code base. On watchOS it draws with Core Graphics inside a SwiftUI shell instead of
  using SwiftUI controls.
- [Uno Platform 6.7](https://platform.uno/blog/uno-platform-6-7/): Wear OS as an opt-in for an Android
  project (AndroidX Wear libraries and manifest entries). The watch UI is still yours to build, and there
  is no watchOS.

## License

[MIT](LICENSE). Four packages also bundle third-party software under its own licenses, each listed with its license
in the package's `THIRD-PARTY-NOTICES.txt`. Two bundle Google's Android libraries, unchanged:
`Kebechet.Watchious.Hosts.WearOS` (Wear Compose Material 3, Apache-2.0) and `Kebechet.Watchious.Health` (Health
Services and its protos, Apache-2.0, and the protobuf runtime it repackages, BSD-3-Clause). `Kebechet.Watchious.Sdk`
ships the Wear OS live host (`live/WearOS/watchious-live.apk`), an app built with AndroidX, Kotlin, kotlinx and other
libraries, all Apache-2.0, and shrunk by R8. `Kebechet.Watchious.Preview` has Google's Material Icons Round font (Apache-2.0), and the SDK's
image tool that one and Roboto (Apache-2.0), with which it draws the picture of a Tile.
