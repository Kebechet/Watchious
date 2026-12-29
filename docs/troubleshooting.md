# Troubleshooting

[Where an app's logs are](#where-the-logs-are), what the codes of a Watchious build mean, and what to do about each. The compiler's and
the SDK's messages link here. [Errors of .NET, Android and Apple's tools](#errors-with-other-codes) that a watch app often meets are at the end.

To turn a warning off, add it to `NoWarn` in the project: `<NoWarn>$(NoWarn);WATCHIOUS023</NoWarn>`. In C# code,
`#pragma warning disable WATCHIOUS023` turns off a compiler's one for a few lines; for the markup of a page it does nothing.

Something missing on the computer or on the Mac? `dotnet msbuild -t:WatchiousDoctor -tl:off` in the project's folder looks for
all of it at once.

## Where the logs are

`dotnet run` starts the app and shows its log until Ctrl+C, on every platform. Write to it with `ILogger`, which any page or service can
inject:

```razor
@using Microsoft.Extensions.Logging
@inject ILogger<MainPage> Log

<Button Text="Start" OnClick="@(() => Log.LogInformation("Started"))" />
```

An app that you started on the watch itself logs too. To read it:

| The app runs on | |
|---|---|
| Wear OS, emulator or watch | `adb logcat -s Watchious DOTNET AndroidRuntime mono-rt`, and with `-d` only what is there already |
| The watchOS simulator | `xcrun simctl spawn booted log stream --level debug --predicate 'subsystem == "<ApplicationId>.watchkitapp"'` on the Mac, or `log show --last 10m` in place of `log stream --level debug` for what is there already |
| An Apple Watch | Console.app on the Mac: choose the watch on the left, press Start, and search for `<ApplicationId>.watchkitapp` |
| The computer: the preview, live mode | The terminal that `dotnet run` was started in. In [live mode](../README.md#preview-inspector-and-live-mode) the watch only draws, and the app runs here |

What shows up there:

| | `dotnet run` | Wear OS | Apple Watch and simulator |
|---|---|---|---|
| `ILogger`, from `Debug` in a Debug build and from `Information` in a Release build | ✅ | The tag `Watchious` | The app's subsystem, with the class as the category |
| Watchious's own messages, such as an exception in an event handler | ✅ | The tag `Watchious` | The app's subsystem |
| `Console.WriteLine` and `Console.Error` | ✅ | The tag `DOTNET` | ⚠️ `<private>` in place of the text |
| `Debug.WriteLine` and `Trace.WriteLine` | ❌ | A tag of Android's, `app_process64` or `app_process32` | Not tried |
| An exception that ends the app | ✅ | The tags `Watchious` and `AndroidRuntime` | The app's subsystem, and [a crash report](shipping.md#reading-a-crash-report) |

⚠️ On an Apple Watch use `ILogger`, not `Console`. .NET writes the console with Apple's `NSLog`, whose text the system log has replaced with
`<private>` [since watchOS 26](https://developer.apple.com/documentation/watchos-release-notes/watchos-26-release-notes#NSLog). Only
`dotnet run` and Xcode still show it. The log doesn't keep `Debug` lines for later either: `log show` has them only from `Information` up.

⚠️ **In a Release build .NET's own exceptions have a name instead of a text**, such as `Arg_KeyNotFoundWithKey, steps` for "The given key
'steps' was not present in the dictionary." .NET for Android and .NET for iOS leave the texts out
([`UseSystemResourceKeys`](https://learn.microsoft.com/dotnet/core/deploying/trimming/trimming-options#trim-framework-library-features)) to
make the app smaller. The exception's type, its stack trace and the texts of your own exceptions and Watchious's stay. This in the
project brings the texts back, and adds about 0.2 MB to the download of the template's app on Wear OS:

```xml
<PropertyGroup>
  <UseSystemResourceKeys>false</UseSystemResourceKeys>
</PropertyGroup>
```

⚠️ Before you publish a log: the live host's own lines, with the tag `WatchiousLive` on Wear OS, have
[the development token](../README.md#the-token) in the address.

## Pages and routes

### WATCHIOUS037

*Error.* A page names a control or a parameter that doesn't exist, or gives a control a content that it doesn't have. Without this error
the page would build, and then show "Something went wrong" when it opens, or nothing at the control's place. Correct the name. The
[changelog](../CHANGELOG.md) lists what was renamed or removed. For a component in another namespace, add its `@using`; the compiler's
own warning `RZ10012` for the same place says so too.

A component of your own that passes unknown names on to something else has a `[Parameter(CaptureUnmatchedValues = true)]` and gets no
error.

### WATCHIOUS038

*Warning.* A page has an HTML element, such as `<div>` or `<p>`. No watch draws HTML: a Debug build marks the place with ⚠️, and a
Release build shows only the controls inside. Use `VStack`, `HStack` and `Label` instead. For a class library whose pages are also for a
browser, turn the warning off with `NoWarn`.

### WATCHIOUS001

*Warning.* Two pages would get the same helper in `Routes`, such as `Routes.Workout(int)`: their class names are the same, or
differ only by the ending `Page`, and so are their parameters. The second page's route works, but has no helper. Rename one
of the pages.

### WATCHIOUS002

*Warning.* The route has a form that Watchious navigation doesn't support, so the page isn't registered. Use literal segments
and parameters, `{Name}` or `{Name:int}`, with the constraints `int`, `long`, `bool`, `double`, `float`, `decimal`, `guid` and
`datetime`. Only the last parameter can be optional.

### WATCHIOUS004

*Error.* Two pages have the same route, so navigation can't tell them apart. The names of parameters don't make a difference:
`/items/{Id:int}` and `/items/{Number:int}` are the same. Change one of them.

### WATCHIOUS005

*Warning.* Two routes match some of the same addresses, and neither takes precedence, such as `/items/{Id:int}` and
`/items/{Id:long}`. Give one of them a literal segment of its own.

### WATCHIOUS016

*Warning.* A Release build for Wear OS keeps only the Material icons it knows the app shows. It reads them from the `.razor`
and `.cs` files, and this `MaterialIcon` is an expression. The icon shows in a Debug build and is missing in a Release build. List every
icon it can be in the app's project, which also ends the warning there:

```xml
<ItemGroup>
  <WatchiousMaterialIcon Include="Hiking;DirectionsBoat" />
</ItemGroup>
```

When the page is in a class library, the list still goes in the app's project. The library's own warning ends with
`NoWarn` in the library. The build doesn't see the icons of pages that come from a NuGet package and gives no warning for them: list
those too.

### WATCHIOUS039

*Warning.* A `MaterialIcon` in a `.razor` file, or a `WatchiousMaterialIcon` in the project, isn't among the Material icons of Compose, which
draws them on Wear OS. A Debug build shows its name with a ⚠️, a Release build nothing, or the page's `Icon` if it has one. The two usual
reasons:

- **The name is written as on Google's page.** Compose writes `directions_boat` as `DirectionsBoat` and `3d_rotation` as `_3dRotation`. The
  warning says how.
- **It is a Material Symbol.** [Google's page](https://fonts.google.com/icons) shows this newer set first, and Compose has only the older one:
  choose [Material Icons](https://fonts.google.com/icons?icon.set=Material+Icons) there.

### WATCHIOUS032

*Error.* The code uses `NativeView`, with which an app draws a control itself. Its API is experimental and can change with any
version. To use it, turn the error off, for example in the project: `<NoWarn>$(NoWarn);WATCHIOUS032</NoWarn>`. See
[Native views](../README.md#native-views).

## The project

### WATCHIOUS006

*Error.* The app's `WatchiousAppIcon` or `WatchiousNotificationIcon` can't be drawn; the message says why. Either the platform has more than one item, or the
file is missing or has an unsupported format, or a size or color in the item can't be read. See
[App icon](../src/Watchious.Sdk/README.md#app-icon).

### WATCHIOUS007

*Error.* The app has a `WatchiousAppIcon` and an icon of the platform's own: an `AppIcon` set in
`Platforms/watchOS/Assets.xcassets`, or an `android:icon` in the Wear OS manifest. Remove one of the two.

### WATCHIOUS028

*Warning.* A `Toggle`, `CheckBox` or `RadioButton` has neither a `Text` nor a `Description`, or a `Slider` or `Stepper` has no
`Description`, so all that VoiceOver and TalkBack can say for it is whether it is on, or its value. Give a `Toggle`, `CheckBox` or
`RadioButton` a `Text`. When the page shows the control's name
elsewhere, for example in a `Label` above it, give it a `Description`, which only screen readers say:
`<Toggle Description="Sound" @bind-IsOn="hasSound" />`, `<Slider Description="Volume" @bind-Value="volume" />`. A `Stepper` with a
content of its own says that.

### WATCHIOUS027

*Warning.* The picture that Wear OS shows a notification with has no transparent part. Wear OS draws it in one color, so it is a
full white rectangle there. Either the `WatchiousAppIcon` is such a picture, for example a finished edge-to-edge icon, or the
`WatchiousNotificationIcon` is. Give the app a picture with a transparent background:
`<WatchiousNotificationIcon Include="Resources/AppIcon/notification.svg" />`. The build says it only when it draws the icon. See
[App icon](../src/Watchious.Sdk/README.md#app-icon).

### WATCHIOUS030

*Warning.* A picture in `Resources/Images` is far larger than any watch's screen. It makes the app larger, and a watch decodes all of
its pixels to show it, four bytes for each one, so a large one can end the app. Give it the size it is shown at, and the build makes a
small one for each watch: `<WatchiousImage Update="Resources/Images/photo.jpg" BaseSize="200,150" />`. The build says it only when it
looks at the images again, after one of them has changed. See [Images](../src/Watchious.Sdk/README.md#images).

### WATCHIOUS031

*Error.* An image in `Resources/Images` can't be drawn. The message says which one and why:

- It isn't an SVG, PNG or JPEG file, or it is damaged.
- Its `BaseSize` isn't a size, such as `40,20`, or `40` for both sides.
- Two have the same name, such as `logo.svg` and `logo.png`: `<Image Source="logo" />` could be either. Or the project file has a
  `<WatchiousImage Include="..." />` for a file in `Resources/Images`, which the SDK takes by itself: write `Update`.

### WATCHIOUS029

*Error.* Something is wrong with the app's [languages](../README.md#localization) or its translated names:

- A `WatchiousApplicationTitle` has no `Language`. `ApplicationTitle` is the name in the app's own language and in all that have none.
- Something isn't the name of a language, such as `sk` or `pt-BR`: a `Language`, or one in `WatchiousLanguages`.
- The app has a second name, which Wear OS would show in every language: remove `android:label` from `<application>` in
  `Platforms/WearOS/AndroidManifest.xml`, and `Label` from `[Activity]` in `MainActivity.cs`. `ApplicationTitle` takes their place.

### WATCHIOUS008

*Error.* A package's `WatchiousWatchOSHostSource` item names `HostCapabilities` that the watchOS host doesn't know. It comes
from a package newer than the app's Kebechet.Watchious.Sdk, or from a mistake in a package of your own. The message lists the
known ones.

### WATCHIOUS009

*Error.* `WatchiousExactAlarms` takes `None`, `Schedule` or `Use`.

### WATCHIOUS010

*Error.* `WatchiousRuntimeSession` takes `SelfCare`, `Mindfulness`, `PhysicalTherapy` or `SmartAlarm`. See
[Runtime sessions and alarms](../src/Watchious.Sdk/README.md#runtime-sessions-and-alarms).

### WATCHIOUS012

*Error of the watchOS build.* A package, or a property such as `WatchiousBackgroundLocation` or `WatchiousBackgroundRecording`, needs a
usage description or an entitlement that only the app can give. The message names the package or the property, and the items to add to the
project. See
[Permissions and capabilities](../src/Watchious.Sdk/README.md#permissions-and-capabilities).

### WATCHIOUS013

*Warning.* The app uses a service without the usage description, permission or entitlement that the platform wants for it, so
the service throws on the watch. Add the item or the property that the message names. See
[Permissions and capabilities](../src/Watchious.Sdk/README.md#permissions-and-capabilities). A `GlanceRelevance` doesn't throw: without it
the watch [never shows the card by itself](system-integration.md#when-an-apple-watch-shows-it-by-itself).

### WATCHIOUS014

*Error.* A `WatchiousUsageDescription` or `WatchiousEntitlement` has a name that neither Watchious nor the platform knows, or a
usage description has no `Text`, or `LocationAlways` stands without `Location`. The message lists the known names, or what is
missing.

### WATCHIOUS015

*Error.* A file in `Resources/Images`, or a `WatchiousNotificationSound`, has a name that Android doesn't take for a resource. Use lowercase letters, digits and
`_`, and start with a letter: `my_photo.png`, not `My-Photo.png`. `Source` in `<Image Source="my_photo" />` changes with it, and so does
the channel's `Sound`.

### WATCHIOUS022

*Warning.* The Watchious packages of a solution don't have the same version. They are built and tested together, so an app that
mixes them can fail to start, or miss what the newer one added. There are two places for it:

- **A package version**, in `Directory.Packages.props` or in the app's project. Give every `Kebechet.Watchious` package the
  version of the app's `<Project Sdk="Kebechet.Watchious.Sdk/...">`.
- **The `Import` of `Watchious.Sdk.Companion.targets`** in an iPhone app's project, whose `Version` isn't the one that the
  watch project names. One build uses an SDK in one version only, so the watch app gets the `Import`'s. MSBuild reports this as
  `MSB4240` too.

### WATCHIOUS041

*Error.* A [`WatchiousComplication`](system-integration.md#complications) or a [`WatchiousGlanceCard`](system-integration.md#cards) in the
project can't be built, and the message says what is wrong with it. The one without a `Language` declares it: an id of small letters,
digits and `_`, once, with a `Title`, and for a complication one or more `Types`. A `PreviewValue` is a share of the ring, from 0 to 1. Those
with a `Language` only translate its texts:

```xml
<WatchiousComplication Include="steps" Title="Steps" Types="ShortText;RangedValue" />
<WatchiousComplication Include="steps" Title="Schritte" Language="de" />
```

The id is also the one in `builder.AddComplication<StepsComplication>("steps")`, or in `builder.AddGlanceCard<StepsCard>("steps")`.

### WATCHIOUS042

*Warning.* The build draws the picture that Wear OS's list of Tiles shows for a [`WatchiousGlanceCard`](system-integration.md#cards), and its
font has only Latin, Greek and Cyrillic letters. A card whose title or `PreviewText` has others, such as Arabic or Japanese ones, gets a
picture without its texts, and only in one of its languages, the picture of the app's own language there. The Tile itself shows every
language. Give the card a picture of your own, 400 x 400 pixels, such as a screenshot of its Tile:

```xml
<WatchiousGlanceCard Include="steps" Title="歩数" PreviewImage="steps_tile" />
```

`steps_tile` is one of the app's images: `Resources/Images/steps_tile.png`. Or leave it as it is, and turn the warning off with
`<NoWarn>$(NoWarn);WATCHIOUS042</NoWarn>`.

## The Apple Watch

### WATCHIOUS003

*Error:* the installed .NET for iOS doesn't have a function that a watch app calls to start. *Warning:* it has all of them, but
this Kebechet.Watchious.Sdk wasn't tested with it. See
[another .NET for iOS version](../src/Watchious.Sdk/README.md#watchious003-another-net-for-ios-version).

### WATCHIOUS011

*Error.* A watch app needs .NET for iOS 27.0 or newer, and the .NET SDK that builds the app brings an older one: .NET SDK
11.0.100 has 26.0 for `net10.0` until its workloads are updated. Run `dotnet workload update` (.NET for iOS 27.3 for `net10.0`
comes with workload set `11.101.2` and needs Xcode 27.3), or pick the .NET 10 SDK in the project's folder with
`dotnet new globaljson --sdk-version 10.0.404 --roll-forward latestFeature`, or change the project to `net11.0-watchos`. See
[a .NET for iOS that is too old](../src/Watchious.Sdk/README.md#watchious011-a-net-for-ios-that-is-too-old).

### WATCHIOUS018

*Error.* Apple's tools run only on a Mac. Build there, or set `WatchiousRemoteMac` to `user@host` of a Mac that this computer
reaches over ssh with a key ("From Windows" under
[Project and packaging](../README.md#project-and-packaging)). An iPhone app with a watch app inside is built on the Mac itself.

### WATCHIOUS019

*Warning.* With `WatchiousRemoteMac`, the Mac builds from the project's files, and this build was given a property that isn't in
them, such as `-p:ApplicationId=...`. The Mac's build uses the project's own value. Set the property in the project file or in a
`Directory.Build.props`. These go to the Mac anyway: `Configuration`, `RuntimeIdentifier`, `ApplicationVersion`,
`ApplicationDisplayVersion`, `BuildIpa`, the signing properties (`CodesignKey`, `CodesignProvision`, `CodesignEntitlements`,
`WatchiousContainerProvision`, `WatchiousExtensionProvision`, `WatchiousGlanceProvision`, `WatchiousAutomaticProvisioning`, `WatchiousDevelopmentTeam`, `WatchiousAppStoreConnect…`), `WatchiousDevice`, `WatchiousLaunchArguments`, `WatchiousCompanionAppBundleIdentifier`,
`WatchiousRuntimeSession`, `WatchiousTestedIOSSdkVersions`, and live mode's port and URL.

### WATCHIOUS020

*Error.* Nothing on the Mac can sign the app for a real Apple Watch, and the message says what the closest provisioning
profiles lack. [Signing for an Apple Watch](../README.md#signing-for-an-apple-watch) says how the build chooses, and
[the setup guide](setup-watchos.md#a-real-apple-watch) has all steps for a first watch. What each reason means:

- **None is for the app, or there is no certificate:** let Xcode make both with `WatchiousAutomaticProvisioning=true`. The watch
  app's bundle identifier is `<ApplicationId>.watchkitapp`, unless `WatchiousBundleIdentifier` says otherwise.
- **It doesn't have the watch:** a profile lists the watches it is for. Register the watch, then make the profile again.
- **It doesn't allow an entitlement:** the App ID lacks a capability that the app asks for, such as HealthKit. A profile whose
  App ID ends with `*` allows none of them. Add the capability to the App ID, then make the profile again.
- **It is for a certificate that isn't on the Mac:** the certificate's private key is on the computer that made it.
- **The keychain is locked:** over ssh it is, also in a build from Windows. `WatchiousRemoteBeforeBuild` names a command that
  the Mac runs first, such as a script that unlocks it with `security unlock-keychain`.
- **An App Store package** (`BuildIpa`) needs two App Store profiles: the watch app's (`CodesignProvision`) and one for
  `ApplicationId`, the iPhone stub around it (`WatchiousContainerProvision`).
- **It is about an extension:** each `WatchiousWatchOSExtension` has an App ID and a profile of its own, with the capabilities of its
  own entitlements, such as the App Group (`WatchiousExtensionProvision`). `….watchkitapp.Glance` is the one that the build makes for
  the app's [complications](system-integration.md#on-a-real-apple-watch-and-in-the-app-store) (`WatchiousGlanceProvision`).

### WATCHIOUS021

*Error.* iOS installs a watch app from inside an iPhone app only when its bundle identifier begins with the iPhone app's and a
dot. Give both projects the same `ApplicationId`, or set `WatchiousBundleIdentifier` in the watch project.

### WATCHIOUS036

*Error.* The watch app inside an iPhone app has another version than the iPhone app, which App Store Connect refuses. The build
passes the iPhone project's `ApplicationDisplayVersion` and `ApplicationVersion` on to the watch app, but a `CFBundleShortVersionString`
or `CFBundleVersion` in the watch project's `Platforms/watchOS/Info.plist` wins over them. Remove both keys there.

### WATCHIOUS040

*Error.* A `WatchiousWatchOSExtension` can't go into the watch app: it is no folder with Swift files and no `.appex`, its bundle
identifier isn't the watch app's with a dot and a name after it, or two of them have the same name. [How to add
one](system-integration.md#a-widget-of-your-own-on-an-apple-watch).

### WATCHIOUS023

*Warning of the watchOS build.* The code opens a socket with .NET's own classes: `Socket`, `TcpClient`, `TcpListener`,
`UdpClient`, `ClientWebSocket` or `SocketsHttpHandler`. They use BSD sockets, which
[don't work on watchOS](https://developer.apple.com/documentation/technotes/tn3135-low-level-networking-on-watchos). The
simulator allows them, so the code works until it runs on a watch.

⚠️ Use `HttpClient` without a handler of your own: it goes through Apple's URLSession. So does a client from `AddHttpClient`
(`IHttpClientFactory`), for which the watchOS build replaces .NET's default handler. In place of a WebSocket, ask the server
again at an interval, or let it send a [push notification](../README.md#push-notifications).

Apple allows an app low-level networking while it streams audio or runs a call, but only through its own Network framework and
URLSession, not through these classes. Turn the warning off for code that never runs on an Apple Watch.

### WATCHIOUS035

*Warning of the watchOS build.* The code uses a class, method or property of the iPhone that Apple doesn't offer on watchOS. A watch
app is built with the C# bindings of .NET for iOS, which has all of the iPhone's, so the compiler accepts it. What happens when the app
runs differs. In the simulator of watchOS 27.2, for example:

| C# | |
|---|---|
| `new CHHapticEngine(out _)` | throws a `RuntimeException` |
| `new WKWebViewConfiguration()` | ⚠️ ends the app |
| `new CLLocationManager().StartMonitoringSignificantLocationChanges()` | comes back without an error |
| `UIDevice.CurrentDevice` | answers, because watchOS has the class for itself |

⚠️ Don't use one that answers either: an app in the App Store
[may only use public APIs](https://developer.apple.com/app-store/review/guidelines/#2.5.1).

Look the API up in [Apple's documentation](https://developer.apple.com/documentation/), which names the platforms of each one. Often a
service of Watchious does the same, or there is a class for the watch, such as `CBCentralManager` where `CBPeripheralManager` is missing.

The warning's list comes from the headers of Apple's SDKs for iOS and watchOS 27.2.

### WATCHIOUS024

*Error.* The app couldn't be installed or started on the Apple Watch. The message has the reason that Apple's `devicectl` gave.
A watch that wasn't reachable is most often asleep: wake it, keep it on the Mac's Wi-Fi with Bluetooth on, and look for it in
`xcrun devicectl list devices`. A watch that isn't there hasn't been [paired with the Mac](setup-watchos.md#2-pair-the-watch-with-the-mac), or
not since its last update of watchOS.

## Running the app

### WATCHIOUS026

*Warning of `dotnet watch`.* Hot Reload doesn't work on a watch with `net10.0-android`: .NET for Android doesn't start it
there, and .NET 10's Mono tells Blazor that it is off (https://github.com/dotnet/runtime/issues/136155).
The app runs, but a change doesn't show. Any of these does:

- `dotnet watch -f net11.0-android`, in an app [on .NET 11](../README.md#net-11): it runs on CoreCLR, where Hot Reload works.
- `dotnet watch -f net10.0`, the preview on the computer.
- `dotnet watch -f net10.0 -- --live`, [live mode](../README.md#preview-inspector-and-live-mode): the watch draws the app that runs on the computer.

### WATCHIOUS034

*Warning.* The Wear OS app gets no [Baseline Profile](../README.md#start-up-profile), so Android interprets its Java code at the first
starts after an installation. The app works all the same. The text after it says why:

- `…profgen doesn't exist`: the Android SDK has no command-line tools. Install them with Android Studio's SDK Manager
  ("Android SDK Command-line Tools"), or with `dotnet build -t:InstallAndroidDependencies -f net10.0-android
  -p:AndroidSdkDirectory=<Android SDK> -p:AcceptAndroidSDKLicenses=true`.
- `Failed to parse …rules.txt`: a library of the app has a `baseline-prof.txt` with a mistake in it. The text shows the line.

`<WatchiousUseBaselineProfile>false</WatchiousUseBaselineProfile>` in the project builds without a profile and without this warning.

### WATCHIOUS033

`dotnet build -t:WatchiousScreenshots` takes [pictures of the app's pages](../src/Watchious.Sdk/README.md#pictures-for-the-stores) for the
stores.

*Error.* It couldn't take them:

- `The app has no page for /…`: a `WatchiousScreenshot` item has a route that no page has.
- It ran for the preview (`-f net10.0`), for a Release build, or for a real Apple Watch (`-r ios-arm64`). The pictures come from a Debug
  build, on a Wear OS emulator or watch, or in the watchOS simulator.
- An error of the app, whose text follows.
- The Mac has no simulator of the name or UDID that `Device` gives, or none of a size that App Store Connect takes.

*Warning.* The pictures are there, but the store won't take their size. Google Play wants square ones of 384x384 pixels or more: take them on
a round watch. App Store Connect has a [list of sizes](https://developer.apple.com/help/app-store-connect/reference/app-information/screenshot-specifications/),
which the 40, 41 and 42 mm watches aren't on.

### WATCHIOUS043

*Error.* The app was installed and runs, but `-p:WatchiousShowTile` or `-p:WatchiousShowComplication` couldn't [show it on the
watch](system-integration.md#working-on-complications-and-cards). The message ends with the reason:

- **The app has no tile or complication with this name:** the message lists those that it has. The name is the `Include` of the
  `WatchiousGlanceCard` or the `WatchiousComplication`, or the class of a service of the app, without its namespace.
- **The app hasn't said what it shows:** its class didn't answer within 30 seconds, or it failed. The [log](#where-the-logs-are)
  has the exception.
- **`Complication slot is out of range`:** this watch face has no slot with this number. Try another
  `WatchiousComplicationSlot`, or another watch face.
- **Any other text** is the watch's own answer.

## This computer and the Mac

### WATCHIOUS025

*Error.* The doctor (`dotnet msbuild -t:WatchiousDoctor -tl:off`) found something missing that a build needs. The message
says what, and the command or the page to install it. Run the doctor again afterwards. The guides for [an Apple Watch
app](setup-watchos.md) and [a Wear OS app](setup-wearos.md) go through all of it in order. Where a build has an error of its own
for a problem, the doctor uses that code: `WATCHIOUS011`, `WATCHIOUS018` or `WATCHIOUS020`.

It checks what the project's `TargetFrameworks` need:

- **.NET:** the SDK that `dotnet` picks in the project's folder, and the `global.json` that decides it.
- **Wear OS:** the `android` workload, the JDK, the Android SDK with the app's platform, and the watches and emulators that
  adb sees.
- **watchOS,** on this Mac or, with `-p:WatchiousRemoteMac=user@host`, over ssh: the login, .NET with its workloads, the .NET
  for iOS version, Xcode and its license, and the watchOS simulator. With `-p:RuntimeIdentifier=ios-arm64`, for a real Apple
  Watch, the certificates and provisioning profiles instead of the simulator.

It changes nothing. ⚠️ Use `dotnet msbuild`, not `dotnet build`: that one restores first, and stops at a missing workload
(`NETSDK1147`) before the doctor runs.

## Errors with other codes

They come from .NET, Android's or Apple's tools, and don't say what they mean for a watch app.

### NETSDK1147

*To build this project, the following workloads must be installed.* .NET needs the `android` workload for a project that targets Wear OS,
already for its restore, so also for the preview: `dotnet workload install android`. A Mac that builds the watchOS app needs `ios` too. The
[doctor](#watchious025) says what is missing and in which version. To look at the preview only, make the app with `--platforms watchos`,
which needs no workload on Windows and Linux.

### NETSDK1135

*SupportedOSPlatformVersion 27.0 cannot be higher than TargetPlatformVersion 26.0.* The .NET for iOS on the Mac is older than watchOS 27, as
the first workloads of .NET 11 have it for `net10.0-watchos`. Kebechet.Watchious.Sdk now says [`WATCHIOUS011`](#watchious011) in its place, which has the
ways out.

### NETSDK1242

*Building Android projects with the Mono runtime is not supported in .NET 11.0 and later.* Android has only CoreCLR there. Remove `UseMonoRuntime` from the project. An app that needs
Mono stays on `net10.0-android`: [.NET 11](../README.md#net-11).

### MSB4236

*The SDK 'Kebechet.Watchious.Sdk/…' specified could not be found.* NuGet didn't find that version:

- The version in the project's first line doesn't exist. The
  [versions on nuget.org](https://www.nuget.org/packages/Kebechet.Watchious.Sdk#versions-body-tab) do.
- A `nuget.config` in or above the project's folder leaves out nuget.org.
- The version is `WATCHIOUS_SDK_VERSION_VALUE`: the template was installed from this repository's folder, where it has no version. Pass
  `--sdk-version <version>` to `dotnet new watchious`.

### MSB4240

*Multiple versions of the same SDK … cannot be specified.* An iPhone app and the watch app inside it name two versions of
Kebechet.Watchious.Sdk, and the build takes the iPhone app's for both. Give both the same: [`WATCHIOUS022`](#watchious022).

### XA0126 and XAFD7000

*Fast Deployment failed on the watch.* The project sets `EmbedAssembliesIntoApk` to `false`, which turns on Fast
Deployment. It doesn't work on a Wear OS emulator (`XA0126`), or over wireless adb (`XAFD7000`). Remove the property: Watchious then puts the whole app
into the APK, and only for the processor of the watch that it runs on.

### This version of .NET for iOS requires Xcode …

Each .NET for iOS is made for one version of Xcode. The [tested pairs](../README.md#supported-versions) are the safe choice. With several
versions of Xcode on the Mac, `sudo xcode-select -s /Applications/Xcode_27.2.app` picks one. `-p:ValidateXcodeVersion=false` builds with
another Xcode anyway. That is for a try, not for a release.

### CoreDeviceError 4000, 4016 and 12040

*An Apple Watch isn't reached.* The Mac installs over Wi-Fi, through a tunnel that is gone while the watch sleeps: it is asleep (`4016`), out of reach
or just waking up (`4000`), or not ready for the developer files that Xcode puts on it (`12040`). `dotnet run` tries five times and then says
[`WATCHIOUS024`](#watchious024). Keep the watch awake, on the same Wi-Fi as the Mac, with Bluetooth on.

### A path on the Mac becomes a Windows path

Git Bash turns an argument that looks like a path into one of Windows, such as `/Users/me/watch.mobileprovision` into
`C:/Program Files/Git/Users/me/watch.mobileprovision`, or the route in `--watchious-route=/detail/7`. Put `MSYS_NO_PATHCONV=1` in front of the command:

```bash
MSYS_NO_PATHCONV=1 dotnet build -f net10.0-watchos -r ios-arm64 -p:WatchiousRemoteMac=me@my-mac \
    -p:CodesignProvision=/Users/me/watch.mobileprovision
```

PowerShell and the command prompt don't do this.

## Maps

### WATCHIOUS044

*Warning.* The app has a [`Map`](../README.md#maps), and Google shows its streets on Wear OS only with a key of the app's own. Without one the map
is a sketch: the pins, the lines and the user over an empty grid. Give the key to the build as the property or the environment variable
`WatchiousGoogleMapsKey`, or set the property to `none` for an app that does without the streets.

If the streets still don't come with a key, the log of the watch has a line with `Authorization failure`: the key isn't valid, "Maps SDK for Android"
isn't turned on in its project, or its restriction names another `ApplicationId` or certificate.

### WATCHIOUS045

*Error.* A [`WatchiousAppIntent`](system-integration.md#siri-and-shortcuts) in the project can't be built, and the message says what is wrong with
it. The one without a `Language` declares it: an id of small letters, digits and `_`, once, with a `Title`. With `Phrases` it also needs an
`Icon` or an `AppleSymbol`, and each phrase has `{app}` in the place of the app's name. An `ActionButton`
([more](system-integration.md#workouts-on-the-action-button)) is `StartWorkout`, which needs `OpensApp="true"`, or `PauseWorkout` and
`ResumeWorkout`, one of each. Those with a `Language` only translate its texts, each phrase the one in the same place:

```xml
<WatchiousAppIntent Include="start_run" Title="Start run" Phrases="Start a run with {app}" Icon="Run" />
<WatchiousAppIntent Include="start_run" Language="de" Title="Lauf starten" Phrases="Starte einen Lauf mit {app}" />
```

The id is also the one in `builder.AddAppIntent<StartRun>("start_run")`.

### WATCHIOUS046

*Error.* A [`WatchiousControlWidget`](system-integration.md#controls-in-the-control-center) in the project can't be built, and the message says
what is wrong with it. The one without a `Language` declares it: an id of small letters, digits and `_`, once, with a `Title`, an `Icon` or an
`AppleSymbol`, and exactly one of `Route`, `AppIntent` and `IsToggle="true"`. With an `AppIntent`, the title and the icon can come from the
`WatchiousAppIntent` with that id, which the project has to have. Those with a `Language` only translate its texts:

```xml
<WatchiousControlWidget Include="week" Title="Week" Icon="Calendar" Route="/week" />
<WatchiousControlWidget Include="week" Language="de" Title="Woche" />
```

The id of a toggle is also the one in `builder.AddControlToggle<RemindersToggle>("reminders")`.

### WATCHIOUS047

*Error.* The app's [watch face](system-integration.md#a-watch-face-for-wear-os) can't be built, and the message says why:

- **The item in the project.** An app has one `WatchiousWatchFace`: a folder, with a `Title`. Those with a `Language` have only the title in
  another language, and name the same folder:

  ```xml
  <WatchiousWatchFace Include="Platforms/WearOS/WatchFace" Title="Steps" />
  <WatchiousWatchFace Include="Platforms/WearOS/WatchFace" Language="de" Title="Schritte" />
  ```

- **A file that is missing**: `raw/watchface.xml`, the face, or `drawable/preview.png`, its picture.
- **A complication** in the face that the project doesn't have, or not with this type. Add the type to the `Types` of its
  `<WatchiousComplication>`.
- **"Google's validator refuses the watch face".** The face isn't as the [Watch Face
  Format](https://developer.android.com/reference/wear-os/wff/watch-face) wants it. The message names the element, but not its line. An
  element or attribute of a newer version of the format needs that `FormatVersion`.
- **"Google's validator can't be downloaded".** The computer needs the internet once, or `WatchiousWatchFaceValidator` a
  [copy](system-integration.md#the-check-at-build-time).

## Live mode

### WATCHIOUS017

*Error.* `dotnet build -t:WatchiousLive` couldn't start the live host; the message says why. The most frequent reasons:

- The target framework is the preview's. Run it with `-f net10.0-android` or `-f net10.0-watchos`.
- No watch or emulator is connected to adb, or there is more than one: pick one with `-p:Device=<serial>`.
- adb isn't installed, or isn't where .NET for Android looks for it: `-p:AdbToolPath=<folder>`.
- A real Apple Watch can't reach `localhost`: it needs this computer's address in `-p:WatchiousLiveUrl`.
- The port is taken on the remote Mac: choose another with `-p:WatchiousLivePort`.

### adb is slow or doesn't answer

A live host that was left open on a Wear OS watch goes on trying to reach the computer, and each try holds up adb there: on
Windows for two seconds when `dotnet run -- --live` has ended. Its log, `%TEMP%\adb.log`, then says
`failed to connect to socket 'tcp:5293'`. Close the live host on the watch, or run
`adb shell am force-stop com.kebechet.watchious.live`. It tries only while it is on the screen, and after the first ten failures
every 15 seconds.
