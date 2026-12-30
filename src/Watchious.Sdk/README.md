# Kebechet.Watchious.Sdk

The MSBuild SDK of [Watchious](https://github.com/Kebechet/Watchious), a .NET MAUI alternative for Wear OS and watchOS,
using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as native SwiftUI
on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it does

A Watchious app is one project for both watches, like a MAUI app, and names this SDK with its version. The template
writes it for you:

```bash
dotnet new install Kebechet.Watchious.Templates
dotnet new watchious -n MyWatchApp
```

```xml
<Project Sdk="Kebechet.Watchious.Sdk/<version>">

  <PropertyGroup>
    <TargetFrameworks>net10.0-android</TargetFrameworks>
    <!-- A watchOS build needs a Mac: this one, or a remote one through WatchiousRemoteMac=user@host. -->
    <TargetFrameworks Condition="$([MSBuild]::IsOSPlatform('OSX')) Or '$(WatchiousRemoteMac)' != ''">$(TargetFrameworks);net10.0-watchos</TargetFrameworks>
    <!-- The desktop preview, for debugging the pages: dotnet run -f net10.0. -->
    <TargetFrameworks>$(TargetFrameworks);net10.0</TargetFrameworks>
    <OutputType>Exe</OutputType>
    <RootNamespace>MyWatchApp</RootNamespace>
    <ApplicationId>com.companyname.mywatchapp</ApplicationId>
    <ApplicationTitle>MyWatchApp</ApplicationTitle>
    <ApplicationDisplayVersion>1.0</ApplicationDisplayVersion>
    <ApplicationVersion>1</ApplicationVersion>
  </PropertyGroup>

  <ItemGroup>
    <WatchiousAppIcon Include="Resources/AppIcon/appicon.svg" BackgroundColor="#17122B" />
  </ItemGroup>

</Project>
```

`<version>` is the version of this package: the template writes its own, the one all Watchious packages share, and
`dotnet new watchious --sdk-version <version>` writes another. To update Watchious in an app, change this one number;
the SDK adds the other packages at its own version. ⚠️ No package tool finds a new version of an SDK, and some solutions name the
version in more places: [Updating Watchious](https://github.com/Kebechet/Watchious#updating-watchious). The target frameworks are:

- `net10.0-android`: the Wear OS app, built with .NET for Android (the `android` workload);
- `net10.0-watchos`: the watchOS app. .NET has no watchOS target, so the SDK builds it with .NET for iOS (the `ios`
  workload) and NativeAOT, and links it into a SwiftUI host. It needs Xcode on a Mac;
- `net10.0`: the desktop preview, which runs the pages on the computer, where a .NET debugger works.

Each of them reports C# that an Apple Watch can't run, such as JSON without a `JsonSerializerContext` (`IL2026`, `IL3050`):
[what to write instead](https://github.com/Kebechet/Watchious#c-that-fails-only-on-an-apple-watch).

The SDK adds the Watchious packages of its own version itself: `Kebechet.Watchious.Controls`, the host of the watch
(`Kebechet.Watchious.Hosts.WearOS` or `Kebechet.Watchious.Hosts.watchOS`) and `Kebechet.Watchious.Preview` for the
preview. The optional packages, `Kebechet.Watchious.Messaging`, `Kebechet.Watchious.Health`, `Kebechet.Watchious.Push`,
`Kebechet.Watchious.Glance`, `Kebechet.Watchious.ActivityRecognition`, `Kebechet.Watchious.Audio`, `Kebechet.Watchious.Bluetooth`,
`Kebechet.Watchious.Maps`, `Kebechet.Watchious.Controls.Maps`, `Kebechet.Watchious.Media`, `Kebechet.Watchious.FoundationModels`,
`Kebechet.Watchious.InAppBilling`, `Kebechet.Watchious.Authentication` and `Kebechet.Watchious.AppIntents`, an app adds itself, at the SDK's version,
`$(WatchiousVersion)`:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.Health" Version="$(WatchiousVersion)" />
</ItemGroup>
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off these references and give
each `Kebechet.Watchious.*` package the solution uses a `PackageVersion` there, at this package's version written out:
a library project of the solution has no `$(WatchiousVersion)`. The SDK ignores the entries of the packages it adds
itself. An update changes the SDK's version and these entries together: the build warns about an entry left at another
version (`WATCHIOUS022`).

## App icon

One item draws the app's icon for both watches, from an SVG or a PNG:

```xml
<ItemGroup>
  <WatchiousAppIcon Include="Resources/AppIcon/appicon.svg"
                    ForegroundSize="65%"
                    ForegroundTintColor="#FFFFFF"
                    BackgroundColor="#512BD4"
                    BackgroundFile="Resources/AppIcon/background.svg" />
</ItemGroup>
```

| Setting | What it is | Default |
|---|---|---|
| `Include` | The picture: an SVG, PNG or JPEG, drawn as large as fits into `ForegroundSize`, its own margins included | required |
| `ForegroundSize` | How much of the icon's width the picture takes, from `1%` to `100%`. `100%` for a finished edge-to-edge icon | `65%` |
| `ForegroundTintColor` | Paints every shape of the picture in one color, its transparency kept | the picture's own colors |
| `BackgroundColor` | The color behind the picture: `#RRGGBB`, `#AARRGGBB` or `#RGB` | black |
| `BackgroundFile` | An image behind the picture (SVG, PNG or JPEG), covering the icon, over `BackgroundColor` | none |

Both watches show an app icon cut into a circle, and `ForegroundSize` is a share of the width each of them shows, so
the picture is as large on both. The SDK draws, when the app is built:
- watchOS: an opaque 1024×1024 image in the `AppIcon` set of an asset catalog, from which `actool` makes every size;
- Wear OS: an adaptive icon (`@mipmap/appicon`, its background, foreground and one-color layers), which the SDK names in the
  manifest, the icon of notifications (below), and the splash screen: the same icon, 48 dp large on black, while the app starts, as
  [Google Play asks for](https://developer.android.com/docs/quality-guidelines/wear-app-quality) (WO-V15). It is in the theme
  `Theme.Watchious`. ⚠️ The template's manifest uses that theme; an older app changes one attribute of `<application>` in
  `Platforms/WearOS/AndroidManifest.xml`: `android:theme="@style/Theme.Watchious"`. An app with a theme of its own names it as the
  `parent`: `<style name="MyTheme" parent="Theme.Watchious">`.

**Notifications on Wear OS:** a watch shows the icon of a notification, and of a workout or session on the watch face, in one
color, so only the shape of its opaque parts is left. The SDK draws it from the picture in `Include`, without the background. When
that doesn't work as a shape, for example because the picture has no transparent parts (`WATCHIOUS027`), give it one of its own:

```xml
<WatchiousNotificationIcon Include="Resources/AppIcon/notification.svg" />
```

Its colors don't matter. It also works in an app without a `WatchiousAppIcon`; an app with neither shows its launcher icon there,
usually a plain dot. C# code that builds an Android notification itself finds the icon as `@drawable/watchious_notification_icon`.
watchOS shows the app's icon by itself.

A different icon for one watch is an item with a condition:
`Condition="$([MSBuild]::GetTargetPlatformIdentifier('$(TargetFramework)')) == 'watchos'"` (or `'android'`).
Without the item, an app keeps its icon each platform's own way: `Platforms/watchOS/Assets.xcassets` with an
`AppIcon` set, and `android:icon` in `Platforms/WearOS/AndroidManifest.xml`. The build fails when one is there along
with the item (`WATCHIOUS007`), and when a platform has more than one item or the item can't be drawn: a missing or
unsupported file, a size or color it can't read (`WATCHIOUS006`, with the reason).

The image tool (`imagetool/` in this package) runs with the `dotnet` that builds the app and draws with SkiaSharp and
Svg.Skia, as MAUI's own image tool does. It carries their native libraries for Windows, macOS and Linux (x64 and Arm64).

## Images

The files in `Resources/Images` (`.svg`, `.png` and `.jpg`) are the app's images, which `<Image Source="logo" />` shows by their name
without the extension. A name has only lowercase letters, digits and `_`, and starts with a letter (`WATCHIOUS015`).

An SVG is drawn when the app is built, in the pixels each watch needs, so that it is sharp. It has its own size, unless the project
file gives it another one, in points on watchOS and dp on Wear OS, as MAUI's `BaseSize`:

```xml
<ItemGroup>
  <WatchiousImage Update="Resources/Images/logo.svg" BaseSize="40,40" />
  <WatchiousImage Update="Resources/Images/photo.jpg" BaseSize="200,150" />
</ItemGroup>
```

A PNG or JPEG with a `BaseSize` is made smaller in the same way, which a photo needs: a watch decodes all pixels of a picture to
show it, four bytes for each, so one of 4000 x 3000 takes 46 MB and more. ⚠️ Without a `BaseSize` it goes into the app as it is, with one
pixel for each point or dp, and one that is far larger than a screen gets the warning `WATCHIOUS030`. A picture keeps its proportions
within the `BaseSize`.

- watchOS: `logo@2x.png` in the app's bundle, as every Apple Watch has two pixels for a point.
- Wear OS: `drawable-hdpi`, `drawable-xhdpi` and `drawable-xxhdpi`. No watch has fewer pixels, so there is no `drawable-mdpi`.
- The preview shows the picture of an Apple Watch.

`EnableDefaultWatchiousImages` set to `false` takes only the files that the project names with `<WatchiousImage Include="..." />`.

## Fonts

The files in `Resources/Fonts` (`.ttf` and `.otf`) are the app's fonts, as MAUI's `MauiFont`.
[`ConfigureFonts`](https://github.com/Kebechet/Watchious#fonts-of-your-own) gives them the names that a page uses. Wear OS has them as
assets in `assets/fonts`, watchOS in the app's bundle, and the preview next to its program. `<WatchiousFont Include="../Shared/Inter.ttf" />`
adds one of another folder, and `EnableDefaultWatchiousFonts` set to `false` takes only those.

## Files

The files in `Resources/Raw` and its folders go into the app as they are: `IFileSystem.OpenAppPackageFileAsync("plans/week.json")` opens
`Resources/Raw/plans/week.json`. Wear OS has them as assets, watchOS in the app's bundle, and the preview next to its program. Names that
start with a dot are left out.

```xml
<ItemGroup>
  <WatchiousAsset Include="../Shared/week.json" LogicalName="plans/week.json" />
  <WatchiousNotificationSound Include="Resources/Sounds/chime.wav" />
</ItemGroup>
```

GPX files in the folder `Simulation` are routes for the simulated watch of the preview and live mode, and `phone.json` there has the
answers of its phone. No watch app contains them.

`LogicalName` is a file's name in the app. `WatchiousNotificationSound` is the sound of a notification channel on Wear OS
(`NotificationChannel.Sound = "chime"`), an Android resource, so its name has the same rule as an image's (`WATCHIOUS015`).

`EnableDefaultWatchiousAssets` set to `false` takes only the files that the project names with `<WatchiousAsset Include="..." />`.

## Languages

The app's languages are those of its resx files, and the watch's own texts of it are items
([how an app is translated](https://github.com/Kebechet/Watchious#localization)):

```xml
<PropertyGroup>
  <NeutralLanguage>en</NeutralLanguage>
  <ApplicationTitle>Counter</ApplicationTitle>
</PropertyGroup>
<ItemGroup>
  <WatchiousApplicationTitle Include="Zähler" Language="de" />
  <WatchiousUsageDescription Include="Location" Language="de" Text="Zeigt, wo du bist." />
</ItemGroup>
```

| Setting | What it is | Default |
|---|---|---|
| `NeutralLanguage` | The language of `ApplicationTitle`, of the texts without a `Language` and of the resx file without one | `en` |
| `WatchiousApplicationTitle` | The app's name in another language | `ApplicationTitle` |
| `Language` of `WatchiousUsageDescription` | The text of a permission question in another language | the text without a `Language` |
| `WatchiousLanguages` | The app's other languages (`de;pt-BR`), in place of those of the resx files, for texts that are elsewhere | the languages of the resx files of the project and of the projects it references |

- watchOS: `CFBundleDevelopmentRegion` and `CFBundleLocalizations` in Info.plist, and an `InfoPlist.strings` for each language. The app's name is
  both `CFBundleDisplayName` and `CFBundleName`, as watchOS shows either.
- Wear OS: the string `@string/watchious_app_title` as the app's `android:label`, and a
  [locale config](https://developer.android.com/guide/topics/resources/app-languages), with which the user can pick the app's
  language where the watch's settings have that. ⚠️ `android:label` in the manifest and `Label` in `MainActivity.cs` would be a
  second name: with a `WatchiousApplicationTitle` the build stops at them (`WATCHIOUS029`).

## Runtime sessions and alarms

`<WatchiousRuntimeSession>` names the kind of the app's `IRuntimeSession` (`Kebechet.Watchious.Essentials`): `SelfCare`,
`Mindfulness`, `PhysicalTherapy` or `SmartAlarm`; the build fails with `WATCHIOUS010` for another value. From it the SDK
writes what each platform needs:

- watchOS: the kind's [background mode](#permissions-and-capabilities).
- Wear OS: a foreground service, with the permissions `FOREGROUND_SERVICE`, that of its type, `POST_NOTIFICATIONS`,
  `WAKE_LOCK`, and `HIGH_SAMPLING_RATE_SENSORS` for the type `health`. `SmartAlarm` adds `TURN_SCREEN_ON` and
  `USE_EXACT_ALARM`, the latter not with `<WatchiousExactAlarms>Schedule</WatchiousExactAlarms>`, where the user allows
  alarms in the watch's settings.

The service's type is `health`, or `systemExempted` for `SmartAlarm`. `<WatchiousRuntimeSessionServiceType>` sets
[another one](https://developer.android.com/develop/background-work/services/fgs/service-types), such as `mediaPlayback` for
a spoken meditation; ⚠️ `StartAsync` fails when the type needs a permission that the app doesn't have.

## Location with the wrist down

`<WatchiousBackgroundLocation>true</WatchiousBackgroundLocation>` lets `IGeolocation` (`Kebechet.Watchious.Essentials`) go on
while the app isn't on the screen, for a `GeolocationListeningRequest` with `Background`
([more](https://github.com/Kebechet/Watchious#location)). From it the SDK writes what each platform needs, next to the
app's `WatchiousUsageDescription` for the `Location`:

- watchOS: the background mode `location`.
- Wear OS: a foreground service of the type `location`, with the permissions `FOREGROUND_SERVICE`,
  `FOREGROUND_SERVICE_LOCATION` and `POST_NOTIFICATIONS`.

## Recording with the wrist down

`<WatchiousBackgroundRecording>true</WatchiousBackgroundRecording>` lets `IAudioRecorder` (`Kebechet.Watchious.Audio`) go on while the
app isn't on the screen, for `AudioRecorderOptions` with `Background`
([more](https://github.com/Kebechet/Watchious#sounds-and-recording)). From it the SDK writes what each platform needs, next to the
app's `WatchiousUsageDescription` for the `Microphone`:

- watchOS: the background mode `audio`.
- Wear OS: a foreground service of the type `microphone`, with the permissions `FOREGROUND_SERVICE`,
  `FOREGROUND_SERVICE_MICROPHONE` and `POST_NOTIFICATIONS`.

## Permissions and capabilities

What an app asks the watch for stands once in its project, for both platforms:

```xml
<ItemGroup>
  <WatchiousUsageDescription Include="Location" Text="Shows where you are on the map." />
  <WatchiousUsageDescription Include="Motion" Text="Counts your steps." />
  <WatchiousEntitlement Include="HealthKit" />
  <WatchiousBackgroundMode Include="audio" />
</ItemGroup>
```

| `WatchiousUsageDescription` | For | Info.plist on watchOS | Permissions on Wear OS |
|---|---|---|---|
| `Location` | `IGeolocation`; `ICompass` on watchOS; routes of workouts (`Kebechet.Watchious.Health`) | `NSLocationWhenInUseUsageDescription` | `ACCESS_FINE_LOCATION`, `ACCESS_COARSE_LOCATION` |
| `LocationAlways`, with `Location` | `Permissions.LocationAlways` | `NSLocationAlwaysAndWhenInUseUsageDescription` | `ACCESS_BACKGROUND_LOCATION` |
| `Motion` | `IPedometer`, `IActivityRecognition`; `IBarometer` and `IAltimeter` on watchOS | `NSMotionUsageDescription` | `ACTIVITY_RECOGNITION` |
| `Microphone` | `IAudioRecorder` of `Kebechet.Watchious.Audio`, `Permissions.Microphone` | `NSMicrophoneUsageDescription` | `RECORD_AUDIO` |
| `Bluetooth` | `IBluetooth` of `Kebechet.Watchious.Bluetooth`, `Permissions.Bluetooth` | `NSBluetoothAlwaysUsageDescription` | `BLUETOOTH_CONNECT`, `BLUETOOTH_SCAN` with `neverForLocation`; up to Android 11 `BLUETOOTH`, `BLUETOOTH_ADMIN`, `ACCESS_FINE_LOCATION` |
| `HealthRead`, `HealthWrite` | `Kebechet.Watchious.Health` | `NSHealthShareUsageDescription`, `NSHealthUpdateUsageDescription` | the package brings them |
| any key of Info.plist that starts with `NS` | your own Swift | that key | none |

| `WatchiousEntitlement` (watchOS only) | For | Key |
|---|---|---|
| `HealthKit` | `Kebechet.Watchious.Health` | `com.apple.developer.healthkit` |
| `HealthKitBackgroundDelivery` | `IHeartRateHandler` of `Kebechet.Watchious.Health`, with `WatchiousHealthInBackground` | `com.apple.developer.healthkit.background-delivery` |
| `PushNotifications` | `Kebechet.Watchious.Push` | `aps-environment`, with the environment of the provisioning profile |
| `SignInWithApple` | `IAppleSignInAuthenticator` of `Kebechet.Watchious.Authentication` | `com.apple.developer.applesignin` |
| `PrivateCloudCompute` | `Kebechet.Watchious.FoundationModels` | `com.apple.developer.private-cloud-compute`, which [Apple gives to small developers](https://developer.apple.com/private-cloud-compute/) |
| `TimeSensitiveNotifications`, `CriticalAlerts` | `NotificationInterruptionLevel` | `com.apple.developer.usernotifications.time-sensitive`, `….critical-alerts` |
| any other entitlement by its key, with a `Value` unless it is `true` | your own Swift | that key |

- `Text` is what watchOS shows when it asks the user, and App Store review reads it.
- ⚠️ A real Apple Watch also needs each entitlement as a capability of the App ID on developer.apple.com, and a provisioning
  profile made after it was turned on. With `WatchiousAutomaticProvisioning=true` Xcode does both
  ([signing](https://github.com/Kebechet/Watchious#signing-for-an-apple-watch)).
- `WatchiousBackgroundMode` is for watchOS, and the packages add theirs. watchOS reads the modes from two keys:
  `WKBackgroundModes` for `workout-processing`, `self-care`, `mindfulness`, `physical-therapy`, `alarm` and
  `underwater-depth`, and `UIBackgroundModes` for the others, such as `audio`, `location` and `remote-notification`. The item
  gets the right one by itself.
- A key in the app's own `Platforms/watchOS/Info.plist` or `Platforms/watchOS/Entitlements.plist` (or the file that
  `CodesignEntitlements` names) wins over the item. Background modes from both come together. An entitlement with a list,
  such as app groups, belongs in that file. The app's own Wear OS manifest works along with the items too.
- With `Bluetooth` the app tells Android that it doesn't find out where the user is from the Bluetooth devices around (`neverForLocation`).
  Android then doesn't want the location for a scan, and leaves out beacons. An app that looks for beacons has the permission in its own
  manifest, `<uses-permission android:name="android.permission.BLUETOOTH_SCAN" />`, and declares `Location` too.
- An app that needs an item on one platform only gives it a condition. An app with `IBarometer` or `IAltimeter` and no `IPedometer` needs no
  permission on Wear OS:
  `Condition="$([MSBuild]::GetTargetPlatformIdentifier('$(TargetFramework)')) == 'watchos'"`.

### What the build reports

- `WATCHIOUS013`, a warning: the app, or a class library with its pages, uses a service without its declaration, so the
  service throws on the watch. It comes from a build for a watch, not from one for the preview.
- `WATCHIOUS012`, an error of the watchOS build: a package, or a property such as `WatchiousBackgroundLocation`, can't work
  without a usage description or an entitlement. It names the package or the property, and the items to add.
- `WATCHIOUS014`, an error: an item with an unknown name, a usage description without a `Text`, or `LocationAlways` without
  `Location`.

A package of your own states its needs in its `build/<package id>.targets`:

```xml
<ItemGroup>
  <WatchiousBackgroundMode Include="workout-processing" />
  <WatchiousRequiredUsageDescription Include="HealthRead" RequiredBy="My.Package" />
  <WatchiousRequiredEntitlement Include="HealthKit" RequiredBy="My.Package" />
</ItemGroup>
```

## Widget extensions on watchOS

Widgets on the watch face and in the Smart Stack are in a program of their own inside the watch app, written in Swift. (For a
[complication](https://github.com/Kebechet/Watchious/blob/main/docs/system-integration.md#complications), a
[card](https://github.com/Kebechet/Watchious/blob/main/docs/system-integration.md#cards) or a
[control](https://github.com/Kebechet/Watchious/blob/main/docs/system-integration.md#controls-in-the-control-center) from C#, the package
`Kebechet.Watchious.Glance` writes it.) The item names its folder, and the build compiles, signs and packs it with the app ([a
complete
example](https://github.com/Kebechet/Watchious/blob/main/docs/system-integration.md#a-widget-of-your-own-on-an-apple-watch)):

```xml
<ItemGroup>
  <WatchiousWatchOSExtension Include="Platforms/watchOS/Widgets" />
</ItemGroup>
```

| Metadata | What it sets | Default |
|---|---|---|
| `BundleIdentifier` | the extension's identifier, which has to be the watch app's with a dot and a name after it | the watch app's and the folder's name |
| `DisplayName` | the name under which the watch lists the widgets | `ApplicationTitle` |
| `Entitlements` | the property list with its entitlements | `Entitlements.plist` in the folder |
| `CodesignProvision` | its provisioning profile for a real Apple Watch: a file, or an installed profile's UUID or name | the property `WatchiousExtensionProvision`, or what the build finds on the Mac |

- **In the folder:** the Swift files, and optionally an `Info.plist`, an `Assets.xcassets`, `*.xcstrings` and any other file,
  which goes into the extension as it is. The build writes the rest of the Info.plist: the folder's own keys win, but the
  version is always the app's.
- **An extension of another kind** than WidgetKit's names its `NSExtension` in the folder's `Info.plist`.
- **An extension built with Xcode** goes in with the path of its `.appex` instead of the folder.

## The doctor

```bash
dotnet msbuild -t:WatchiousDoctor -tl:off                                     # in the project's folder
dotnet msbuild -t:WatchiousDoctor -tl:off -p:WatchiousRemoteMac=me@my-mac     # the Mac too, over ssh
dotnet msbuild -t:WatchiousDoctor -tl:off -p:RuntimeIdentifier=ios-arm64      # for a real Apple Watch: the signing
```

It looks for everything that the app's builds need, for each watch in `TargetFrameworks`, and prints one line per check: the
.NET SDK and its workloads, the JDK and the Android SDK, adb's devices, ssh to the Mac, .NET for iOS, Xcode, the watchOS
simulator, certificates and provisioning profiles. For what is missing it names the command that installs it, and it exits
with 1. It installs and changes nothing.

⚠️ **Use `dotnet msbuild`, not `dotnet build`,** which restores first and stops at a missing workload before the doctor runs.
Keep `-tl:off`: otherwise a terminal shows only the errors.

## Privacy manifest and export compliance on watchOS

App Store Connect refuses an app that uses some of Apple's APIs without a
[reason in its privacy manifest](https://developer.apple.com/documentation/bundleresources/describing-use-of-required-reason-api).
.NET and the watch host use four kinds of them, so the build puts a `PrivacyInfo.xcprivacy` with these reasons into every
watch app: file timestamps (`C617.1`), system boot time (`35F9.1`), disk space (`E174.1`) and `UserDefaults` (`CA92.1`).

⚠️ **The app adds what it does itself** in `Platforms/watchOS/PrivacyInfo.xcprivacy`, such as the data it collects
(`NSPrivacyCollectedDataTypes`) and further reasons. The build adds the four above to it.

The build also sets `ITSAppUsesNonExemptEncryption` to false, so that App Store Connect doesn't ask about encryption for each
upload. That is right for an app that uses only the system's encryption, such as HTTPS. An app with its own encryption sets
the key in `Platforms/watchOS/Info.plist`, which wins.

## WATCHIOUS003: another .NET for iOS version

The watchOS app starts .NET for iOS through its internal functions, which any .NET for iOS release can change. (.NET 12 gets
[a function for this](https://github.com/dotnet/macios/pull/27820), which the app uses when it is there.) So a
`net10.0-watchos` build checks the installed .NET for iOS:

- **The error `WATCHIOUS003`** names a function that is gone. The app couldn't start.
- **The warning `WATCHIOUS003`** says that this SDK hasn't been tested with the version. All functions are there, so the app
  most likely works. ⚠️ The build doesn't notice a function that now does something else, so start the app in the simulator or
  on the watch before you release it.

A newer Kebechet.Watchious.Sdk may know the version. Otherwise install a tested one, for .NET 10 the workload set `10.0.404`:

```bash
dotnet workload update --version 10.0.404
```

Run it on the Mac that builds the watchOS app. From Windows or Linux with `WatchiousRemoteMac`, that is the remote Mac,
with the dotnet the remote build uses (`WatchiousRemoteDotnet`, by default `~/.dotnet/dotnet`,
`/usr/local/share/dotnet/dotnet` or the one on the PATH, the first there is):
`ssh user@host '~/.dotnet/dotnet workload update --version 10.0.404'`.

## WATCHIOUS011: a .NET for iOS that is too old

A watch app needs .NET for iOS 27.0 or newer, and the .NET SDK on the Mac decides which one builds it. `dotnet` picks the
newest .NET SDK, and that one can bring an older .NET for iOS for `net10.0`: .NET SDK 11.0.100 builds `net10.0-watchos` with
26.0, until its workloads are updated. The build then stops with `WATCHIOUS011`. Without a `global.json` this happens on
every Mac whose newest .NET SDK is .NET 11 with such workloads, even with .NET 10 installed too. Do one of these:

- Update the workloads: `dotnet workload update`. From workload set `11.101.2` on, .NET 11 has .NET for iOS 27.3 for
  `net10.0`, which needs Xcode 27.3.
- Or pick the .NET 10 SDK, in the project's folder. A remote build from Windows sends the file to the Mac:

  ```bash
  dotnet new globaljson --sdk-version 10.0.404 --roll-forward latestFeature
  ```

- Or target .NET 11: change `net10.0-watchos` to `net11.0-watchos` in the project.

With a .NET 10 SDK that is too old itself, install a newer one and its workloads (`dotnet workload install ios android`).

## Running the app

```bash
dotnet run -f net10.0-android                   # Wear OS: the emulator or a watch
dotnet run -f net10.0-watchos                   # watchOS: the simulator, on a Mac or a remote Mac
dotnet run -f net10.0-watchos --list-devices    # what --device <UDID> can name
```

It asks for a device when there are several, and shows the app's log (`ILogger`, `Console`, an unhandled exception with its C#
stack) until Ctrl+C. What follows `--` goes to the app on watchOS. `dotnet build -t:Run` starts the app and returns, for a
script.

| Property | What it does |
|---|---|
| `WatchiousUseAotProfile` | Wear OS on .NET 10: `false` leaves out the SDK's profile of the Blazor and Watchious methods that a Release build compiles ahead of time. The app gets about 0.7 MB smaller and starts more slowly. Default: `true`. |
| `WatchiousUseBaselineProfile` | Wear OS: `false` leaves the [Baseline Profile](https://developer.android.com/topic/performance/baselineprofiles/overview) out of the Release bundle, which tells Android what of Compose to compile when it installs the app. Default: `true`. |
| `WatchiousLogcatFilter` | Wear OS: which lines `dotnet run` shows, as a [logcat filter](https://developer.android.com/tools/logcat#filteringOutput). Default: the app's own lines and Android's errors |
| `WatchiousDevice` | watchOS: the simulator (name or UDID) or the Apple Watch (UDID), as `--device` |

`dotnet watch -f net11.0-android` changes the running app on a Wear OS watch by Hot Reload. With `net10.0-android` that doesn't
work (`WATCHIOUS026`), and watchOS has none. On both, `dotnet watch -f net10.0 -- --live` does it in [live mode](#live-mode).

## Pictures for the stores

Both stores want screenshots from a watch. List the pages by their routes, `/` for the first one:

```xml
<ItemGroup>
  <WatchiousScreenshot Include="/" Name="start" />
  <WatchiousScreenshot Include="/workout;/goal/Steps" />
</ItemGroup>
```

```bash
dotnet build -t:WatchiousScreenshots -tl:off -f net10.0-android   # a Wear OS emulator or watch connected to adb
dotnet build -t:WatchiousScreenshots -tl:off -f net10.0-watchos   # the watchOS simulator, on a Mac or a remote Mac
```

It builds the app, installs it, opens each page in a newly started app, waits until the screen rests, and saves what the watch
shows as `bin/Screenshots/wearos/<name>.png` or `bin/Screenshots/watchos/<name>.png`. Google Play and App Store Connect take
these files as they are: as large as the screen, without a frame and without an alpha channel.

| Property | What it does |
|---|---|
| `Device` | the watch: its adb serial, or the simulator's name or UDID. On watchOS the default is the largest simulator whose pictures App Store Connect takes: 49 mm, then 46, 45 and 44 mm |
| `WatchiousScreenshotLanguages` | takes each page in these languages, each in a folder of its own: `en;sk` in the project file, `-p:WatchiousScreenshotLanguages=en%3Bsk` in a command. Wear OS can do it since version 4. Default: the watch's language |
| `WatchiousScreenshotsDirectory` | another folder than `bin/Screenshots/` |

- The app has the data that it stored before. So open it once to fill its pages, and to answer the watch's permission questions, which
  would be in the picture.
- For a page that needs a few taps first, write a test with [`RemoteWatch`](https://github.com/Kebechet/Watchious#testing-an-app) and its
  `TakeScreenshotAsync`, which makes the same pictures.
- The time on the picture is the real one.
- A picture of a size that the store refuses gets the warning `WATCHIOUS033`, such as one of a 40, 41 or 42 mm Apple Watch.

## Live mode

`dotnet run -f net10.0 -- --live` runs the app's C# on the computer, where a .NET debugger works (to debug it, start
the `net10.0` framework from the IDE with the argument `--live`, or with the template's launch profile `Live`), and a live host, a watch app without .NET that this
package ships, draws it with the real Compose or SwiftUI controls. In another terminal, start the
live host:

```bash
dotnet build -t:WatchiousLive -tl:off -f net10.0-android   # the Wear OS emulator or a watch connected to adb
dotnet build -t:WatchiousLive -tl:off -f net10.0-watchos   # the watchOS simulator, on a Mac or a remote Mac
```

The watch plays the haptics and shows the notifications, and its sensors, position, battery and accessibility settings reach the app
([all that the watch does itself](https://github.com/Kebechet/Watchious#the-watch-in-live-mode)). The rest is simulated on a page
whose address `dotnet run` prints.

⚠️ **Keep `-tl:off`:** since .NET 9, `dotnet build` in a terminal hides a build's messages, and these say where the live
host runs, how to start the app and, from Windows, that the ssh tunnel to the remote Mac stays open until Ctrl+C.
Without them the tunnel looks like a build that hangs.

The app refuses a live host without a secret token, one per user of the computer, which both sides read from
`~/.watchious/development-token`. When the app runs on another computer than the target, or as another user, add
`-p:WatchiousLiveToken=<token>`, which `dotnet run` prints.

An Apple Watch gets the live host signed as the app itself, which it replaces until the app is run again:
`-r ios-arm64 -p:WatchiousDevice=<watch> -p:WatchiousLiveUrl=http://<computer>:5293`, with the app started with
`--urls=http://0.0.0.0:5293`. ⚠️ **The connection isn't encrypted:** someone who can read the network's traffic, as on an
open Wi-Fi, sees the token and the app's screens. ⚠️ **Keep the watch's screen on:** watchOS suspends an app whose screen is off, the
live host too. ⚠️ **Open it on the watch:** watchOS doesn't bring an app started from the Mac to the front, so tap
Watchious Live, which has a default icon and stands in for the app, if the watch stays on its app grid.

Tried in the Wear OS emulator and the watchOS simulator (from a Mac, and from Windows through a remote Mac), on a Galaxy
Watch7 over adb, and on an Apple Watch SE 3 with the app on Windows.

## License

Watchious is MIT-licensed. The Wear OS live host in this package (`live/WearOS/watchious-live.apk`) is built with
AndroidX, Kotlin and other libraries under the Apache License 2.0, and the image tool (`imagetool/`) carries SkiaSharp
(with Skia, BSD-3-Clause), HarfBuzzSharp and Svg.Skia (MIT; its Svg.Custom under the MS-PL), and the fonts Roboto and
Material Icons Round (Apache License 2.0). The screenshot tool (`screenshottool/`) has the preview's icon font in it, which
is the second of them. `THIRD-PARTY-NOTICES.txt` in the package lists them, with their licenses.

## More

Where an app's logs are, what each `WATCHIOUS` error and warning means, and what to do about it:
[Troubleshooting](https://github.com/Kebechet/Watchious/blob/main/docs/troubleshooting.md).

Running on a watch, a simulator or an emulator, building on a remote Mac from Windows, App Store packaging and iPhone
companion apps: "Project and packaging" in the
[Watchious README](https://github.com/Kebechet/Watchious#project-and-packaging).
