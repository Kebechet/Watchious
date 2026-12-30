# Changelog

What changed for apps, newest version first. [Updating Watchious](README.md#updating-watchious) says how to move an app to a new version.
The versions up to `0.3.1-preview.1` have only their [release pages](https://github.com/Kebechet/Watchious/releases).

## Unreleased

**To update:** change the version in the app's `<Project Sdk="Kebechet.Watchious.Sdk/...">`, and the `Kebechet.Watchious.*` versions in
`Directory.Packages.props`, in test projects and in an iPhone app's `Import`, if the solution has them
([more](https://github.com/Kebechet/Watchious#updating-watchious)).

### Breaking changes and how to update

The build stops at each of the changed names, so change the version first and then go through its errors.

| Was | Now |
|---|---|
| `<Image Width="40" Height="40" />` | `<Image WidthRequest="40" HeightRequest="40" />`, as on every control (https://github.com/Kebechet/Watchious/issues/53) |
| `<Wear.EdgeButton Icon="..." Text="..." OnClick="..." />` | `<ToolbarItem Icon="..." Text="..." OnClick="..." />`. It shows on an Apple Watch too, so remove the `Button` that a page had there for the same action (https://github.com/Kebechet/Watchious/issues/73) |
| `<Apple.Gauge ... />` | `<Gauge ... />`, with the same parameters. It shows on Wear OS too (https://github.com/Kebechet/Watchious/issues/73) |
| `MainActivity` overrides `CreateWatchiousApp()` | Delete the method. `WatchiousProgram.CreateWatchiousApp` makes the app, as on an Apple Watch, or the method that `WatchiousAppFactory` in the project names (https://github.com/Kebechet/Watchious/issues/71) |
| `Health.RequestPermissions(permissions, token)` | `Health.RequestPermissions(permissions, cancellationToken: token)` (https://github.com/Kebechet/Watchious/issues/136) |
| The result's `DeniedPermissions` had the platform's names | It has the permissions themselves (`Kebechet.Types.Health` 7, https://github.com/Kebechet/Watchious/issues/134) |
| An own `INavigation`, `ITheme`, `IBattery`, `IDeviceDisplay`, `IDeviceInfo`, `IGeolocation`, `ILocalNotifications`, `IAmbientMode`, `IAppInfo`, `IFileSystem`, `IPedometer`, `IPhoneMessaging`, `IHealthService` or `IHealthWorkoutService` | They have new members. For a test's fakes, use [`Kebechet.Watchious.Testing`](https://github.com/Kebechet/Watchious#testing-an-app), which has them all (https://github.com/Kebechet/Watchious/issues/104) |
| `WatchiousAllowUntestedIOSSdk` in the project | Delete it. An untested .NET for iOS only gives a warning now (https://github.com/Kebechet/Watchious/issues/70) |

These work differently, with the same code:

- **A location that is turned off throws.** `GetLocationAsync` returned null and `StartListeningForegroundAsync` returned false; both throw
  `FeatureNotEnabledException` now, as in MAUI (https://github.com/Kebechet/Watchious/issues/142).
- **Wear OS leaves beacons out of a Bluetooth scan** of an app with the usage description `Bluetooth`, which no longer needs the location for a
  scan. An app that looks for beacons has the permission `BLUETOOTH_SCAN` in its own manifest
  ([more](https://github.com/Kebechet/Watchious/blob/main/src/Watchious.Sdk/README.md#permissions-and-capabilities)) (https://github.com/Kebechet/Watchious/issues/144).
- **A workout can refuse to start.** `Start` throws `WorkoutStartException` for an activity that the watch doesn't have, and on Wear OS while
  another app's workout runs, until the app passes `WorkoutOptions.ReplaceOtherAppsWorkout`. A swim needs `WorkoutOptions.Swim`
  (https://github.com/Kebechet/Watchious/issues/68, https://github.com/Kebechet/Watchious/issues/134).
- **`RequestPermissions` for health data that Watchious can't read throws** `HealthDataTypeNotSupportedException`. It succeeded without asking
  (https://github.com/Kebechet/Watchious/issues/133).
- **The build looks for permissions and capabilities that the app needs.** A missing one that the Health package needs on an Apple Watch
  stops the build (`WATCHIOUS012`), others give a warning (`WATCHIOUS013`). The items that declare them are in
  [Permissions and capabilities](https://github.com/Kebechet/Watchious#permissions-and-capabilities) (https://github.com/Kebechet/Watchious/issues/159).
- **A page that fails shows "Something went wrong" with "Back" and "Retry".** An Apple Watch showed the stack trace instead of the app, and
  Wear OS nothing. An `IWatchiousErrorHandler` in the app hears of each exception, for example for a crash reporter (https://github.com/Kebechet/Watchious/issues/91, https://github.com/Kebechet/Watchious/issues/92).
- **An image without a size has its own size on an Apple Watch**, as on Wear OS. It filled the space around it. Two images of one name, such
  as `logo.svg` and `logo.png`, stop the build (https://github.com/Kebechet/Watchious/issues/122).
- **A `Button` in a stack in a `List`'s row has to be tapped itself** on an Apple Watch. For a row that is one button, put it into the `List`
  without a stack (https://github.com/Kebechet/Watchious/issues/256).
- **A `Picker` in a `List` is a row on Wear OS too**, which opens the options on a screen of their own. It was a wheel, which it still is with
  `Style="PickerStyle.Wheel"` (https://github.com/Kebechet/Watchious/issues/130).
- **The crown scrolls a page with a `Picker`'s wheel on an Apple Watch too**, until the user touches the wheel, as on Wear OS. The wheel had
  it as the page opened, which it still has with `IsFocused="true"` (https://github.com/Kebechet/Watchious/issues/130).
- **A watch on the charger that doesn't charge** is `BatteryState.NotCharging` on Wear OS, and not `Discharging`
  (https://github.com/Kebechet/Watchious/issues/142).
- **A watch app inside an iPhone app gets the iPhone app's version** (https://github.com/Kebechet/Watchious/issues/154).
- **Music gets quieter while the app speaks** with `ITextToSpeech`. On Wear OS it went on as loud as before, and on an Apple Watch another
  app's music stopped. `SpeechOptions.OtherAudio` pauses it or leaves it alone. A `Pitch` or `Volume` out of its range throws, as in MAUI
  (https://github.com/Kebechet/Watchious/issues/162).
- **Live mode's app on the watch has to be installed again:** `dotnet build -t:WatchiousLive`. Live mode and the inspector have a
  token in their address (https://github.com/Kebechet/Watchious/issues/98, https://github.com/Kebechet/Watchious/issues/109).

An app from an older template should also take over two things for Wear OS. The first shows the app's icon while it starts, the second opens a page from a
notification or a link in the running app:

```diff
 <!-- Platforms/WearOS/AndroidManifest.xml -->
-<application android:label="MyWatchApp" android:theme="@android:style/Theme.DeviceDefault">
+<application android:theme="@style/Theme.Watchious">
```

```diff
 // Platforms/WearOS/MainActivity.cs
-[Activity(Label = "MyWatchApp", MainLauncher = true, Exported = true,
+[Activity(MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleTop,
```

Without the two labels the app has the name that `ApplicationTitle` in the project gives it, also a translated one.

### New

**Controls and pages**

- The build stops at a control or a parameter that doesn't exist, and warns about HTML (https://github.com/Kebechet/Watchious/issues/341) and
  about a `MaterialIcon` that Compose doesn't have (https://github.com/Kebechet/Watchious/issues/355).
- `Scale`, `Rotation`, `TranslationX` and `TranslationY` on every control, `ScaleToAsync`, `RotateToAsync`, `TranslateToAsync` and
  `FadeToAsync` to move one from C#, and a `RepeatingAnimation` for a heart that beats or a dot that blinks
  (https://github.com/Kebechet/Watchious/issues/128).
- The rows of a `List` on Wear OS get smaller and fainter near the top and bottom of the screen, as in the watch's own apps. `Style` has other
  looks, such as a `Carousel`, whose rows come to rest in the middle (https://github.com/Kebechet/Watchious/issues/129).
- `SwipeView` shows actions, such as "Delete", beside a row of a `List` that the user swipes to the side
  (https://github.com/Kebechet/Watchious/issues/129).
- A `List` or `ScrollView` with `StartsAtEnd` opens at its end, such as a chat at its newest message. `ScrollToAsync`, `ScrollToStartAsync`,
  `ScrollToEndAsync` and `ScrollIntoViewAsync` scroll to a row, an item of a `Virtualize` or any control
  (https://github.com/Kebechet/Watchious/issues/129).
- A `ScrollView` with `Orientation="ScrollOrientation.Horizontal"` has its controls beside each other and scrolls to the side, such as a row of
  buttons above a list (https://github.com/Kebechet/Watchious/issues/129).
- `PickerGroup` puts several `Picker` wheels beside each other, and a `Picker`'s `Style` says whether it is a wheel or a row that opens the
  options (https://github.com/Kebechet/Watchious/issues/130).
- `DatePicker`, `TimePicker` and `DurationPicker`: rows that open the watch's own screens, in the user's language and with the 12 or 24
  hours of the watch (https://github.com/Kebechet/Watchious/issues/130).
- `IsFocused` gives a `DigitalCrownRotation`, `Slider`, `Stepper` or `Picker` the crown as the page opens, and tells who has it. A
  `DigitalCrownRotation` also has `Sensitivity`, `IsContinuous`, `IsHapticFeedbackEnabled` and `OnIdle`
  (https://github.com/Kebechet/Watchious/issues/130).
- `ConfigureFonts` and `FontFamily`: a `Label`, `Button` or `NavigationLink` in a font of the app's own, from its `Resources/Fonts`
  (https://github.com/Kebechet/Watchious/issues/130).
- Shapes: `Rectangle`, `RoundRectangle`, `Ellipse`, `Arc`, `Line` and `Path` in `Watchious.Controls.Shapes`, with a color or a gradient as their
  fill and outline, for rings, lines and forms of the app's own (https://github.com/Kebechet/Watchious/issues/131).
- `GraphicsView`: C# draws lines, forms and texts on a canvas, with MAUI's `IDrawable` and `ICanvas`
  (https://github.com/Kebechet/Watchious/issues/131).
- `Chart`: lines, areas, bars, points and rules over numbers, times or categories, in `Watchious.Controls.Charts`
  (https://github.com/Kebechet/Watchious/issues/131).
- [`Map`](README.md#maps) with `Pin`s and `Polyline`s, in the new package `Kebechet.Watchious.Controls.Maps`: it shows the user and follows them, and
  the crown zooms. On Wear OS its streets need a Google Maps key of the app's own (https://github.com/Kebechet/Watchious/issues/143).
- `CheckBox`, and `RadioButton` in a `RadioButtonGroup`, also with a text to tap beside the box
  (https://github.com/Kebechet/Watchious/issues/130).
- `IsPlaceholder` on every control: grey shapes in place of its texts and pictures while the page loads
  (https://github.com/Kebechet/Watchious/issues/129).
- A `List` with a `Refreshing` handler loads its rows again when the user pulls it down at its top
  (https://github.com/Kebechet/Watchious/issues/129).
- Dialogs: alert, action sheet, prompt and confirmations that close by themselves (https://github.com/Kebechet/Watchious/issues/55, https://github.com/Kebechet/Watchious/issues/112).
- `Card`, `Slider`, `Stepper`, `Editor`, `IconButton`, `TabView`, `Grid`, `ZStack`, `Spacer`, `ViewThatFits`, `Section`, `LabeledContent` and
  `Virtualize` for long lists (https://github.com/Kebechet/Watchious/issues/123, https://github.com/Kebechet/Watchious/issues/124,
  https://github.com/Kebechet/Watchious/issues/132, https://github.com/Kebechet/Watchious/issues/117, https://github.com/Kebechet/Watchious/issues/119,
  https://github.com/Kebechet/Watchious/issues/118, https://github.com/Kebechet/Watchious/issues/56, https://github.com/Kebechet/Watchious/issues/105).
- MAUI's margin, padding, size, visibility, opacity and background on every control (https://github.com/Kebechet/Watchious/issues/53), styled texts
  (https://github.com/Kebechet/Watchious/issues/54), theme colors (https://github.com/Kebechet/Watchious/issues/52), button styles
  (https://github.com/Kebechet/Watchious/issues/117), animations (https://github.com/Kebechet/Watchious/issues/126), and taps, long presses and swipes on
  any control (https://github.com/Kebechet/Watchious/issues/123).
- Pages have a title, actions in a toolbar, `OnAppearing` and `OnDisappearing`, and can ask before the user leaves them
  (https://github.com/Kebechet/Watchious/issues/113, https://github.com/Kebechet/Watchious/issues/73, https://github.com/Kebechet/Watchious/issues/57,
  https://github.com/Kebechet/Watchious/issues/120).
- Navigation with parameters and results, absolute and relative routes, modal pages, and pages that open from a notification or a link. The app comes back to its
  pages after the watch ended it (https://github.com/Kebechet/Watchious/issues/114, https://github.com/Kebechet/Watchious/issues/132,
  https://github.com/Kebechet/Watchious/issues/58, https://github.com/Kebechet/Watchious/issues/110).
- Images from SVGs, the internet and bytes, with a tint (https://github.com/Kebechet/Watchious/issues/122). Times, timers and stopwatches that
  update by themselves (https://github.com/Kebechet/Watchious/issues/121).
- The dimmed always-on screen: outlines, placeholders and private texts (https://github.com/Kebechet/Watchious/issues/125).
- Translated texts and app names, right-to-left languages, and what screen readers say (https://github.com/Kebechet/Watchious/issues/116,
  https://github.com/Kebechet/Watchious/issues/261, https://github.com/Kebechet/Watchious/issues/127, https://github.com/Kebechet/Watchious/issues/115).
- The app's own SwiftUI views and composables, experimental (https://github.com/Kebechet/Watchious/issues/72). They can have parts, such as the
  pins on a map, and the whole screen (https://github.com/Kebechet/Watchious/issues/143).

**Watch APIs**

- `IPermissions`, `IVibration`, `IThermalStatus`, `ILauncher`, `IBrowser` and `IOAuthSignIn`, a sign-in without typing on the watch
  (https://github.com/Kebechet/Watchious/issues/140, https://github.com/Kebechet/Watchious/issues/141, https://github.com/Kebechet/Watchious/issues/142,
  https://github.com/Kebechet/Watchious/issues/153).
- Work while the app is closed, transfers that go on without it, and runtime sessions with alarms: `IBackgroundTasks`, `IBackgroundTransfers`,
  `IRuntimeSession` (https://github.com/Kebechet/Watchious/issues/59, https://github.com/Kebechet/Watchious/issues/155,
  https://github.com/Kebechet/Watchious/issues/150).
- Notifications with actions, replies, channels, repeats, groups and pictures, on time on Wear OS (https://github.com/Kebechet/Watchious/issues/63,
  https://github.com/Kebechet/Watchious/issues/149, https://github.com/Kebechet/Watchious/issues/148), and push notifications from a server in the
  new package `Kebechet.Watchious.Push` (https://github.com/Kebechet/Watchious/issues/64).
- A look of the app's own for the notifications of a category on an Apple Watch, a Razor component added with `builder.AddNotificationView`
  (https://github.com/Kebechet/Watchious/issues/165).
- Workouts with calories, distance, pace and route, that survive the end of the app's process and go to the phone. The heart rate without a workout
  (https://github.com/Kebechet/Watchious/issues/65, https://github.com/Kebechet/Watchious/issues/66, https://github.com/Kebechet/Watchious/issues/67,
  https://github.com/Kebechet/Watchious/issues/135, https://github.com/Kebechet/Watchious/issues/136, https://github.com/Kebechet/Watchious/issues/137).
- Laps with `Activity.MarkLap`, goals such as every kilometer with `WorkoutOptions.Goals`, and on Wear OS a workout that pauses by itself while
  the user stands still, with `WorkoutOptions.PauseAutomatically` (https://github.com/Kebechet/Watchious/issues/138).
- Several sports in one workout on an Apple Watch, such as a triathlon, and its heart rate zones, with `IAppleWorkoutService`. How hard a
  workout was, with `WorkoutEffortWriteData` (https://github.com/Kebechet/Watchious/issues/138).
- Plans for an Apple Watch's own Workout app, such as intervals, now or for a day, with `IAppleWorkoutPlanService`
  (https://github.com/Kebechet/Watchious/issues/139).
- [Heights](README.md#heights-and-steps): `IAltimeter` tells how far the watch goes up and down. `IPedometer` also tells the distance, the
  floors, the cadence and the speed on an Apple Watch, and `IDeviceMotion` takes gravity and the arm's movement apart
  (https://github.com/Kebechet/Watchious/issues/143).
- [What the user is doing](README.md#what-the-user-is-doing), such as walking, cycling or being in a vehicle, in the new package
  `Kebechet.Watchious.ActivityRecognition` (https://github.com/Kebechet/Watchious/issues/143).
- [Places](README.md#places) in the new package `Kebechet.Watchious.Maps`: the address of a position and the position of an address with
  `IGeocoding`, and the watch's own map app with `IMap`. Every app has `Location.CalculateDistance`, and a `Location` can be made of two degrees
  (https://github.com/Kebechet/Watchious/issues/143).
- [Bluetooth devices](README.md#bluetooth-devices) in the new package `Kebechet.Watchious.Bluetooth`: `IBluetooth` finds Bluetooth LE devices and
  connects to them, and `HeartRateStrap` reads a heart rate strap (https://github.com/Kebechet/Watchious/issues/144).
- [Sounds and recording](README.md#sounds-and-recording) in the new package `Kebechet.Watchious.Audio`: `IAudioManager` plays the app's sounds and
  records with the microphone, with the wrist down too (https://github.com/Kebechet/Watchious/issues/162).
- [Music and podcasts](README.md#music-and-podcasts) with the screen off in the new package `Kebechet.Watchious.Media`: `IMediaPlayer` has a queue,
  and the watch's media controls and the buttons of headphones turn it. `<Apple.NowPlayingView />` shows the Apple Watch's own media controls on a page
  of the app (https://github.com/Kebechet/Watchious/issues/162).
- [The location with the wrist down](README.md#location), to record a walk or to lead the user: `Background` of a
  `GeolocationListeningRequest`, and `WatchiousBackgroundLocation` in the project (https://github.com/Kebechet/Watchious/issues/143).
- `IHealthService.Today`: the steps, the distance, the floors and the energy since midnight (https://github.com/Kebechet/Watchious/issues/138).
- `IHealthService.GetHealthData`, `GetAggregatedHealthData` and `WriteHealthData`: what an Apple Watch keeps in Health, such as the steps of
  the last days, sleep and the rings, and saving mindful sessions, water and a state of mind. They throw on Wear OS, where only the phone
  keeps such records (https://github.com/Kebechet/Watchious/issues/138).
- Phone messages that wait for the phone and reach a closed app, files and objects (https://github.com/Kebechet/Watchious/issues/152,
  https://github.com/Kebechet/Watchious/issues/156).
- The phone app's latest state (`UpdateApplicationContextAsync`) reaches a closed watch app: `OnApplicationContextChangedAsync` of an
  `IPhoneMessageHandler` (https://github.com/Kebechet/Watchious/issues/466).
- Logs in logcat and Apple's unified log, through `ILogger` (https://github.com/Kebechet/Watchious/issues/93).
- Databases, more of Apple's own frameworks, and a warning for iPhone APIs that an Apple Watch lacks (https://github.com/Kebechet/Watchious/issues/108).
  [An AI model with `IChatClient`](docs/ai.md) (https://github.com/Kebechet/Watchious/issues/160).
  [Apple's own model](docs/ai.md#apples-own-model) on an Apple Watch, without a key or a server, with functions of the app, with
  objects as answers and with pictures in the questions, in the new package `Kebechet.Watchious.FoundationModels`
  (https://github.com/Kebechet/Watchious/issues/163, https://github.com/Kebechet/Watchious/issues/413).
  [The weather where the user is](docs/weather.md) (https://github.com/Kebechet/Watchious/issues/145).
- [Purchases and subscriptions](README.md#purchases-and-subscriptions) through StoreKit 2 and Google Play, in the new package
  `Kebechet.Watchious.InAppBilling` (https://github.com/Kebechet/Watchious/issues/164).
- [Signing in](README.md#signing-in) with the server's own page, in the browser of the phone or on the Apple Watch itself:
  `IOAuthSignIn.SignInWithBrowserAsync`, and `IWebAuthenticator` for a server with a protocol of its own
  (https://github.com/Kebechet/Watchious/issues/164).
- [Accounts of Apple and Google](README.md#accounts-of-apple-and-google): Sign in with Apple on an Apple Watch, and saved passwords, passkeys and
  Google accounts on Wear OS, in the new package `Kebechet.Watchious.Authentication` (https://github.com/Kebechet/Watchious/issues/164).
- [Siri and Shortcuts](docs/system-integration.md#siri-and-shortcuts): Siri, the Shortcuts app and the Action button of an Apple Watch run the
  app's C#, also while the app is closed, in the new package `Kebechet.Watchious.AppIntents`. Swift of the app's own with App Intents, in the app
  and in a widget extension, works too (https://github.com/Kebechet/Watchious/issues/165).
- [Workouts on the Action button](docs/system-integration.md#workouts-on-the-action-button) of an Apple Watch Ultra: the first press starts one, the
  next ones do what `IActionButton` says, such as a lap, and with the side button it pauses and goes on
  (https://github.com/Kebechet/Watchious/issues/165).
- A tap on a Live Activity of the iPhone app opens a page of the Apple Watch app
  ([more](docs/system-integration.md#live-activities-of-the-iphone-app)).
- [Controls](docs/system-integration.md#controls-in-the-control-center) in the Control Center of an Apple Watch, in
  `Kebechet.Watchious.Glance`: a button that opens a page or runs an App Intent, and a switch that a class of the app turns on and off, also
  while the app is closed (https://github.com/Kebechet/Watchious/issues/165).
- The [extra buttons](README.md#extra-buttons) of a Wear OS watch, for a lap or a timer by feel: `IHardwareButtons`
  (https://github.com/Kebechet/Watchious/issues/146).
- [Speech](README.md#speech) over music, and at another speed: `SpeechOptions.OtherAudio` and `SpeechOptions.Rate`
  (https://github.com/Kebechet/Watchious/issues/162).
- [Voice input](README.md#speech): `ISpeechToText` opens the watch's own screen for it, and returns what the user said
  (https://github.com/Kebechet/Watchious/issues/162).
- `ITextToSpeech` reads texts of any length aloud on Wear OS, too, instead of throwing above 4,000 characters
  (https://github.com/Kebechet/Watchious/issues/31).
- [An app's data on the user's next watch](README.md#data-on-a-new-watch): Wear OS's backup leaves out secure storage, which can't be read
  there, the refused permissions and a running workout (https://github.com/Kebechet/Watchious/issues/166).
- [What works outside the app's pages](docs/system-integration.md), such as a Tile and a complication for Wear OS, written in C#
  (https://github.com/Kebechet/Watchious/issues/79).

**Tools**

- .NET 11, next to .NET 10 (https://github.com/Kebechet/Watchious/issues/84).
- `Kebechet.Watchious.Testing`: tests of an app's screens, on the computer and on a watch (https://github.com/Kebechet/Watchious/issues/104).
- The preview simulates a watch with location, sensors, heart rate, battery and a phone, and shows every watch size
  (https://github.com/Kebechet/Watchious/issues/161, https://github.com/Kebechet/Watchious/issues/111). Live mode uses the real watch's
  (https://github.com/Kebechet/Watchious/issues/107).
- `dotnet run` shows the watch's log, and `dotnet watch` changes the running preview (https://github.com/Kebechet/Watchious/issues/87,
  https://github.com/Kebechet/Watchious/issues/81).
- `dotnet msbuild -t:WatchiousDoctor` says what the computer still needs (https://github.com/Kebechet/Watchious/issues/86), and every error of
  the SDK has a code and [an explanation](docs/troubleshooting.md) (https://github.com/Kebechet/Watchious/issues/83),
  which now also says [where the logs are](docs/troubleshooting.md#where-the-logs-are) (https://github.com/Kebechet/Watchious/issues/77).
- **Step-by-step guides** from a new computer to the app on your own watch: [Apple Watch](docs/setup-watchos.md) and
  [Wear OS](docs/setup-wearos.md) (https://github.com/Kebechet/Watchious/issues/78).
- The editor shows what every control, parameter, service and method is for, and how the two watches differ
  (https://github.com/Kebechet/Watchious/issues/85).
- [A reference site](https://kebechet.github.io/Watchious/) has a page for every control and service: its parameters, how the control looks on
  both watches, and the code for it (https://github.com/Kebechet/Watchious/issues/89).
- [Which versions get fixes](README.md#support), how fast Watchious follows a new Xcode or .NET, and
  [how to report a vulnerability](SECURITY.md) (https://github.com/Kebechet/Watchious/issues/89).
- **Complications from C#, on both watches:** the new package `Kebechet.Watchious.Glance` puts a text, a ring, an icon or a time that counts on
  the watch face, and on an Apple Watch into the Smart Stack too. The build makes what the watches need for it, and the preview shows them
  ([how](docs/system-integration.md#complications), https://github.com/Kebechet/Watchious/issues/61).
- **Tiles and Smart Stack cards from C#:** the same package makes a card with a ring, a text or rows, and buttons that open pages. It is a Tile
  on Wear OS and is in the Smart Stack of an Apple Watch. The build also draws the picture for Wear OS's list of Tiles, and the preview shows
  the cards ([how](docs/system-integration.md#cards), https://github.com/Kebechet/Watchious/issues/62).
- **Cards that come up when they are of use:** `GlanceCard.RelevantWhen` tells an Apple Watch at which time or place, or in which situation, it
  should show the card in its Smart Stack by itself
  ([how](docs/system-integration.md#when-an-apple-watch-shows-it-by-itself), https://github.com/Kebechet/Watchious/issues/165).
- **Complications and cards without the detour over the watch face:** the preview goes through their entries and shows a card as both watches
  do, a run on Wear OS puts the Tile or the complication on the watch, and the inspector shows what a watch has stored
  ([how](docs/system-integration.md#working-on-complications-and-cards), https://github.com/Kebechet/Watchious/issues/158).
- **A watch face of the app's own on Wear OS 6 and later:** `WatchiousWatchFace` names a folder of the project with a face in Google's Watch
  Face Format, which can show the app's complications from the start. The build makes and checks the face, the watch installs it with the app
  and updates it with the app, and `IWatchFace` puts it on the watch
  ([how](docs/system-integration.md#a-watch-face-for-wear-os), https://github.com/Kebechet/Watchious/issues/80).
- **An app on a Garmin watch, from the phone:** a Garmin watch can't run C#, so with the new package `Kebechet.Watchious.Garmin` the app
  runs in the app of an Android phone, and the watch shows its pages as native menus. Not tried on a real watch yet
  ([how](docs/setup-garmin.md), https://github.com/Kebechet/Watchious/issues/1).
- The guide says how [the phone or a server](docs/system-integration.md#from-the-phone-or-a-server) changes a complication or a card while
  the app is closed, and both samples do it (https://github.com/Kebechet/Watchious/issues/157).
- **Widgets of your own on an Apple Watch**, written in Swift: `WatchiousWatchOSExtension` names the folder, and the build compiles, signs
  and packs the widget extension with the app
  ([how](docs/system-integration.md#a-widget-of-your-own-on-an-apple-watch), https://github.com/Kebechet/Watchious/issues/60).
- Signing for an Apple Watch by itself (https://github.com/Kebechet/Watchious/issues/88), pictures for the stores, workflows that
  upload to both, and [the way there](docs/shipping.md) (https://github.com/Kebechet/Watchious/issues/90, https://github.com/Kebechet/Watchious/issues/97).
- A build on a remote Mac sends only the files that changed since the last one, and says how many
  (https://github.com/Kebechet/Watchious/issues/167).
- `dotnet new watchious` has `--platforms`, `--framework` and `--tests` (https://github.com/Kebechet/Watchious/issues/82,
  https://github.com/Kebechet/Watchious/issues/84, https://github.com/Kebechet/Watchious/issues/104).
- A faster start on Wear OS: Blazor, Watchious and Compose are compiled ahead of time (https://github.com/Kebechet/Watchious/issues/328,
  https://github.com/Kebechet/Watchious/issues/330).

### Fixed

- A release build of a Wear OS app keeps a `MaterialIcon` that only its C# code names, and the build warns about such a name that isn't written
  out there too (https://github.com/Kebechet/Watchious/issues/61).
- Wear OS: Release builds had no internet (https://github.com/Kebechet/Watchious/issues/48), and every second one could crash at the start or
  lose the heart rate (https://github.com/Kebechet/Watchious/issues/170, https://github.com/Kebechet/Watchious/issues/200,
  https://github.com/Kebechet/Watchious/issues/287).
- Wear OS: pages stayed colored on the always-on screen of Wear OS 6 (https://github.com/Kebechet/Watchious/issues/147), an `HStack` hid what
  didn't fit (https://github.com/Kebechet/Watchious/issues/229), `ProgressView` kept its old value (https://github.com/Kebechet/Watchious/issues/244),
  and a `List` opened at its end (https://github.com/Kebechet/Watchious/issues/241). On Wear OS 5, Material's own controls didn't follow the
  watch's setting for less motion (https://github.com/Kebechet/Watchious/issues/128). On some watches a Release app from its `.apk` didn't know
  its languages and other settings of its project (https://github.com/Kebechet/Watchious/issues/377).
- Wear OS: a workout that was ended right after its start could run on (https://github.com/Kebechet/Watchious/issues/434).
- Wear OS: the wheel of a `Picker` could show another option than `SelectedIndex`: one that the page had refused, or, with five or six
  options, the one before the page's. The preview kept a refused option too (https://github.com/Kebechet/Watchious/issues/442).
- Wear OS: the line of a circular `ProgressView` was so thick on large screens that a text such as "100%" didn't fit into it
  (https://github.com/Kebechet/Watchious/issues/458).
- Apple Watch: `IConnectivity` said that there is no network (https://github.com/Kebechet/Watchious/issues/51), an `HttpClient` from
  `AddHttpClient` had none (https://github.com/Kebechet/Watchious/issues/336), the text typed into a `TextField` was lost
  (https://github.com/Kebechet/Watchious/issues/233), and with .NET SDK 11 every `net10.0-watchos` build failed
  (https://github.com/Kebechet/Watchious/issues/49). In some of its questions watchOS called the app by its project's name instead of
  `ApplicationTitle` (https://github.com/Kebechet/Watchious/issues/164).
- Apple Watch: the settings of a static library (`ForceLoad`, `Frameworks`, `WeakFrameworks` and `LinkerFlags` of its `NativeReference`) were
  ignored, of two libraries with the same file name only one was linked, and a flag for the linker such as `-ObjC` failed the build
  (https://github.com/Kebechet/Watchious/issues/451).
- A build on a remote Mac changed file names like `ľščť.razor`, or failed on them, when it was started outside Git Bash on Windows, and from
  Linux it failed on a `'` in a value (https://github.com/Kebechet/Watchious/issues/404).
- The preview: the children of an `HStack` share its width as on the watch, so a short text beside a long one stays on its line and a large
  picture shrinks. On Wear OS its back button is beside the screen instead of over the page, and a control's `MaterialIcon` or `Icon` stands
  in for an `AppleSymbol`, which was written out (https://github.com/Kebechet/Watchious/issues/464).
- The preview's Apple Watches have the sizes of the real ones: SwiftUI has other buttons, rows, rings and distances on each watch, and the
  preview had one size for all of them, so a page could fit there and not on the watch (https://github.com/Kebechet/Watchious/issues/468).
- An app that started slowly, as in a simulator on a busy Mac, ran on without the inspector that it was started with
  (https://github.com/Kebechet/Watchious/issues/422).
- A Debug build for Wear OS could end with "Java ran out of memory" (XA5213) once the app had a few more libraries
  (https://github.com/Kebechet/Watchious/issues/429).
- Two warnings that an app could do nothing about: `Preferences.Get("name", "")` was said to be possibly null, and every build for the Apple
  Watch missed the orientations of an iPhone app (https://github.com/Kebechet/Watchious/issues/453).
- A page named `RoutesPage` stopped the build, and `MainPage` with a route gave a warning about an entry point. The helper of `RoutesPage` is
  `Routes.RoutesPage()` (https://github.com/Kebechet/Watchious/issues/494).
- `ILogger<T>` couldn't be injected (https://github.com/Kebechet/Watchious/issues/50). Two routes right after each other could open in the wrong
  order (https://github.com/Kebechet/Watchious/issues/319).
