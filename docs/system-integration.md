# Outside the app's pages: complications, Tiles, notifications and background work

What a Watchious app can show and do while its own pages aren't on the screen, on both watches, as of December 2026. The table
says what works today, and what to do about the rest.

- **C#:** a service of Watchious, the same code for both watches.
- **Own code:** no service yet, but the app's own code can do it with the platform's API.
- **No way yet:** a Watchious app can't have it. The issue says what is planned.

Complications, Tiles and Smart Stack widgets that are written once in C# for both watches are planned, and so are watch faces.

| | Apple Watch | Wear OS | Planned |
|---|---|---|---|
| Complication | **Own code:** a widget in Swift ([example](#complications-and-widgets-on-an-apple-watch)) | **Own code:** a service in C# ([example](#a-complication-on-wear-os)) | https://github.com/Kebechet/Watchious/issues/61 |
| Tile | Apple has none | **Own code:** a service in C# ([example](#a-tile-on-wear-os)) | https://github.com/Kebechet/Watchious/issues/62 |
| Smart Stack widget; Wear Widget on Wear OS 7 | **Own code:** the same widget in Swift | **No way yet** in C#: [Wear Widgets](https://developer.android.com/training/wearables/widgets) are written in Kotlin, and nuget.org has no binding. A Tile still works on Wear OS 7 | https://github.com/Kebechet/Watchious/issues/62 |
| Watch face | Apple allows none | **No way yet:** a face is an app of its own without code, in the [Watch Face Format](https://developer.android.com/training/wearables/wff) | https://github.com/Kebechet/Watchious/issues/80 |
| Something that goes on: the icon on the watch face | A workout or a [session](../README.md#watch-apis) keeps the app itself on the screen | **C#:** workouts and `IRuntimeSession` show an ongoing activity. **Own code** for any other ([example](#an-ongoing-activity-on-wear-os)) | |
| Live Activity | The watch shows those of the iPhone app by itself. watchOS has no API to start one | Live Updates on Wear OS 7: **own code**, not tried with Watchious | |
| Notification, now or at a time | **C#:** `ILocalNotifications` | **C#:** the same | |
| Buttons and answers on a notification | **C#:** `ConfigureNotifications` and `INotificationHandler` | **C#:** the same | |
| Push notification | **C#:** [`Kebechet.Watchious.Push`](../README.md#push-notifications) | **C#:** the same | |
| Work in the background, such as a sync | **C#:** `IBackgroundTasks` | **C#:** the same | |
| Downloads and uploads that outlive the app | **C#:** `IBackgroundTransfers` | **C#:** the same | |
| Running on with the wrist down | **C#:** `IRuntimeSession`, or a workout of [`Kebechet.Watchious.Health`](../README.md#phone-messaging-health-and-push-notifications) | **C#:** the same | |
| Alarm | **C#:** `IRuntimeSession` with `SmartAlarm` | **C#:** the same | |
| A link that opens a page | **C#:** [routes](../README.md#opening-a-page-from-outside-the-app) | **C#:** the same | |
| Any other callback of the system | **Own code:** a [host extension](../README.md#system-callbacks-for-your-own-package) in Swift | **Own code:** a `[Service]` or `[BroadcastReceiver]` in C#, or a host extension | |

How the services are used: [Watch APIs](../README.md#watch-apis).

## What the app has to declare

Watchious writes most of it into the watch app's Info.plist, its entitlements and the Android manifest. This is what it writes,
and what is left for the app:

| For | In the app's project | Apple Watch gets | Wear OS gets |
|---|---|---|---|
| Notifications | nothing | | `POST_NOTIFICATIONS`, and `RECEIVE_BOOT_COMPLETED` to set them again after a restart |
| Notifications that come on the minute | `WatchiousExactAlarms` | It needs nothing | `SCHEDULE_EXACT_ALARM` or `USE_EXACT_ALARM` |
| Notifications that break through a Focus | `<WatchiousEntitlement Include="TimeSensitiveNotifications" />` | `com.apple.developer.usernotifications.time-sensitive` | It needs nothing |
| Push | the package, `<WatchiousEntitlement Include="PushNotifications" />`, and `google-services.json` in `Platforms/WearOS` | `aps-environment`, and `remote-notification` in `UIBackgroundModes` | the package's service and permission |
| Background tasks and transfers | nothing | It needs nothing | a job service |
| `IRuntimeSession` | `<WatchiousRuntimeSession>Mindfulness</WatchiousRuntimeSession>` or another kind | `self-care`, `mindfulness`, `physical-therapy` or `alarm` in `WKBackgroundModes` | a foreground service with the permissions of its type |
| Workouts | the package, and the health texts and entitlement that `WATCHIOUS012` names | `workout-processing` in `WKBackgroundModes`, and `com.apple.developer.healthkit` | a foreground service of the type `health` with its permissions |
| Links of the app's own scheme | `<WatchiousUrlScheme>myapp</WatchiousUrlScheme>`, and an `[IntentFilter]` on the `MainActivity` | `CFBundleURLTypes` | the intent filter |
| Links to a website | an `[IntentFilter]` with `AutoVerify = true` on the `MainActivity`, `com.apple.developer.associated-domains` in `Platforms/watchOS/Entitlements.plist`, and a file on the website for each ([Apple](https://developer.apple.com/documentation/bundleresources/entitlements/com.apple.developer.associated-domains), [Google](https://developer.android.com/training/app-links)) | the entitlement | the intent filter |
| A Tile, a complication, an ongoing activity | the attributes in the examples below | | the service |
| A widget: a complication or a card in the Smart Stack | `<WatchiousWatchOSExtension Include="Platforms/watchOS/Widgets" />`, and an App Group in two `Entitlements.plist` | the extension in `PlugIns`, and `com.apple.security.application-groups` for both | |

- Any other key goes into the app's own `Platforms/watchOS/Info.plist`, `Platforms/watchOS/Entitlements.plist` or
  `Platforms/WearOS/AndroidManifest.xml`. The build merges them in, and the app's own keys win
  ([more](../src/Watchious.Sdk/README.md#permissions-and-capabilities)).
- ⚠️ A background mode alone does nothing. watchOS also wants the code that uses it, and App Store review asks what it is for.
- ⚠️ For a real Apple Watch, each entitlement also has to be a capability of the App ID on developer.apple.com.

## Wear OS: Tiles, complications and ongoing activities in C#

A `[Service]` in `Platforms/WearOS` gets into the manifest by its attributes, as in every .NET for Android app. Android starts
the app's process for it, without a screen, and `WatchiousProcess.App.Services` has the services that `WatchiousProgram.cs`
registers ([the app's lifetime](../README.md#the-apps-lifetime)). The examples show the steps of today that the app keeps in
`IPreferences`:

```csharp
public sealed class Steps(IPreferences preferences)
{
    public int Today
    {
        get => preferences.Get("steps", 0);
        set => preferences.Set("steps", value);
    }
}
```

They need a picture `Platforms/WearOS/Resources/drawable/steps.xml`, and Microsoft's bindings in the app's project:

```xml
<ItemGroup Condition="$([MSBuild]::GetTargetPlatformIdentifier('$(TargetFramework)')) == 'android'">
  <!-- For the Tile -->
  <PackageReference Include="Xamarin.AndroidX.Wear.Tiles" Version="1.6.2" />
  <!-- For the complication -->
  <PackageReference Include="Xamarin.AndroidX.Wear.WatchFace.Complications.Data.Source" Version="1.3.0.2" />
  <PackageReference Include="Xamarin.AndroidX.Emoji2.ViewsHelper" Version="1.7.0" />
  <PackageReference Include="Xamarin.AndroidX.Fragment.Ktx" Version="1.9.1" />
  <PackageReference Include="Xamarin.AndroidX.Lifecycle.LiveData.Core.Ktx" Version="2.11.1" />
</ItemGroup>
```

⚠️ Keep the last three. The complication package asks for older versions of them, which don't fit the newer AndroidX packages
that Watchious brings, and the build then stops with "Type androidx.fragment.app... is defined multiple times".

A page tells both that there is something new to show:

```csharp
Steps.Today += 100;
#if ANDROID
StepsTile.Update();
StepsComplication.Update();
#endif
```

### A Tile on Wear OS

`Platforms/WearOS/StepsTile.cs`. A tap opens the page `/week`:

```csharp
using Android.App;
using Android.Content;
using AndroidX.Concurrent.Futures;
using AndroidX.Wear.ProtoLayout;
using Google.Common.Util.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Hosts.WearOS;
using RequestBuilders = AndroidX.Wear.Tiles.RequestBuilders;
using TileBuilders = AndroidX.Wear.Tiles.TileBuilders;
using TileService = AndroidX.Wear.Tiles.TileService;

namespace MyWatchApp;

[Service(Label = "Steps", Icon = "@drawable/steps", Exported = true, Permission = "com.google.android.wearable.permission.BIND_TILE_PROVIDER")]
[IntentFilter([ActionBindTileProvider])]
[MetaData(MetadataPreviewKey, Resource = "@drawable/steps")]
public sealed class StepsTile : TileService
{
    public static void Update() => GetUpdater(Application.Context)!.RequestUpdate(Java.Lang.Class.FromType(typeof(StepsTile)));

    protected override IListenableFuture OnTileRequest(RequestBuilders.TileRequest? request)
    {
        var steps = WatchiousProcess.App.Services.GetRequiredService<Steps>();
        var openWeek = new ModifiersBuilders.Clickable.Builder()
            .SetId("week")!
            .SetOnClick(new ActionBuilders.LaunchAction.Builder()
                .SetAndroidActivity(new ActionBuilders.AndroidActivity.Builder()
                    .SetPackageName(PackageName!)!
                    .SetClassName(Java.Lang.Class.FromType(typeof(MainActivity)).Name)!
                    .AddKeyToExtraMapping(WatchiousActivity.RouteExtra, ActionBuilders.StringExtra("/week")!)!
                    .Build()!)!
                .Build()!)!
            .Build()!;
        var text = new LayoutElementBuilders.Text.Builder()
            .SetText($"{steps.Today} steps")!
            .SetModifiers(new ModifiersBuilders.Modifiers.Builder().SetClickable(openWeek)!.Build()!)!
            .Build()!;
        var tile = new TileBuilders.Tile.Builder()
            .SetResourcesVersion("1")!
            .SetTileTimeline(TimelineBuilders.Timeline.FromLayoutElement(text)!)!
            .Build();
        return CallbackToFutureAdapter.GetFuture(new Answer(tile!))!;
    }

    protected override IListenableFuture OnTileResourcesRequest(RequestBuilders.ResourcesRequest? request)
        => CallbackToFutureAdapter.GetFuture(new Answer(new ResourceBuilders.Resources.Builder().SetVersion("1")!.Build()!))!;

    private sealed class Answer(Java.Lang.Object value) : Java.Lang.Object, CallbackToFutureAdapter.IResolver
    {
        public Java.Lang.Object? AttachCompleter(CallbackToFutureAdapter.Completer? completer)
        {
            completer!.Set(value);
            return null;
        }
    }
}
```

- `AndroidX.Wear.ProtoLayout` has the texts, images, rings and rows of a Tile. The package also brings `AndroidX.Wear.Tiles`
  classes of the same names, which are out of date: take only the three above from there.
- ⚠️ `MetadataPreviewKey` names the picture that the user sees when they choose a Tile. Google's review wants a picture of the
  Tile there ([WO-V10](https://developer.android.com/docs/quality-guidelines/wear-app-quality)), so take a screenshot of it in
  place of the icon.
- To see it, find the name of the service and add it from the computer. `show-tile` takes the number that `add-tile` answers:

  ```bash
  adb shell cmd package query-services --components -a androidx.wear.tiles.action.BIND_TILE_PROVIDER
  adb shell am broadcast -a com.google.android.wearable.app.DEBUG_SURFACE --es operation add-tile --ecn component <the name>
  adb shell am broadcast -a com.google.android.wearable.app.DEBUG_SYSUI --es operation show-tile --ei index 0
  ```

### A complication on Wear OS

`Platforms/WearOS/StepsComplication.cs`. The watch face decides how it looks:

```csharp
using Android.App;
using Android.Content;
using AndroidX.Wear.WatchFace.Complications.Data;
using AndroidX.Wear.WatchFace.Complications.Datasource;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Hosts.WearOS;

namespace MyWatchApp;

[Service(Label = "Steps", Icon = "@drawable/steps", Exported = true, Permission = "com.google.android.wearable.permission.BIND_COMPLICATION_PROVIDER")]
[IntentFilter(["android.support.wearable.complications.ACTION_COMPLICATION_UPDATE_REQUEST"])]
[MetaData(MetadataKeySupportedTypes, Value = "SHORT_TEXT")]
[MetaData(MetadataKeyUpdatePeriodSeconds, Value = "0")]
public sealed class StepsComplication : ComplicationDataSourceService
{
    public static void Update()
        => IComplicationDataSourceUpdateRequester.Create(Application.Context,
            new ComponentName(Application.Context, Java.Lang.Class.FromType(typeof(StepsComplication)))).RequestUpdateAll();

    public override void OnComplicationRequest(ComplicationRequest request, IComplicationRequestListener listener)
        => listener.OnComplicationData(Show(WatchiousProcess.App.Services.GetRequiredService<Steps>().Today));

    // What the user sees while they choose a complication.
    public override ComplicationData? GetPreviewData(ComplicationType type) => Show(4200);

    private ShortTextComplicationData Show(int steps)
    {
        var openWeek = new Intent(this, typeof(MainActivity)).PutExtra(WatchiousActivity.RouteExtra, "/week");
        return new ShortTextComplicationData.Builder(Text($"{steps}"), Text($"{steps} steps"))
            .SetTapAction(PendingIntent.GetActivity(this, 0, openWeek, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable))
            .Build();
    }

    private static PlainComplicationText Text(string text) => new PlainComplicationText.Builder(text).Build();
}
```

- `MetadataKeyUpdatePeriodSeconds` lets the watch ask by itself, every five minutes (`300`) at the most. With `0` it asks only
  after `Update()`, which is easier on the battery.
- `MetadataKeySupportedTypes` lists all types that `OnComplicationRequest` answers, with commas between them.
  `request.ComplicationType` says which one the watch face wants
  ([types](https://developer.android.com/training/wearables/complications/exposing-data)).

### An ongoing activity on Wear OS

`IRuntimeSession` and workouts have one already. For anything else that goes on while the user does something different, such as
playing sound, a foreground service of the app shows it. The package that it needs, `Xamarin.AndroidX.Wear.Ongoing`, comes with
Watchious:

```csharp
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.App;
using AndroidX.Wear.Ongoing;
using Watchious.Hosts.WearOS;

[assembly: UsesPermission(Android.Manifest.Permission.ForegroundService)]
[assembly: UsesPermission(Android.Manifest.Permission.ForegroundServiceMediaPlayback)]

namespace MyWatchApp;

[Service(ForegroundServiceType = ForegroundService.TypeMediaPlayback)]
public sealed class TourService : Service
{
    public static void Start() => Application.Context.StartForegroundService(new Intent(Application.Context, typeof(TourService)));

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        NotificationManager.FromContext(this)!.CreateNotificationChannel(new NotificationChannel("tour", "Tour", NotificationImportance.Low));
        var openTour = PendingIntent.GetActivity(this, 1, new Intent(this, typeof(MainActivity)).PutExtra(WatchiousActivity.RouteExtra, "/tour"),
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);
        var notification = new NotificationCompat.Builder(this, "tour")
            .SetContentTitle("Tour")!.SetSmallIcon(Resource.Drawable.steps)!.SetContentIntent(openTour)!.SetOngoing(true)!;
        new OngoingActivity.Builder(this, 1, notification)
            .SetStaticIcon(Resource.Drawable.steps)!.SetTouchIntent(openTour)!.Build()!.Apply(this);
        StartForeground(1, notification.Build()!, ForegroundService.TypeMediaPlayback);
        return StartCommandResult.Sticky;
    }
}
```

- The icon stands at the bottom of the watch face, and a tap opens the page. ⚠️ The app needs the permission to show
  notifications for it (`ILocalNotifications.RequestPermissionAsync`).
- ⚠️ The service runs until it calls `StopSelf()`, and Google Play asks what it is for. Take the
  [type](https://developer.android.com/develop/background-work/services/fgs/service-types) that fits.

## Complications and widgets on an Apple Watch

[WidgetKit](https://developer.apple.com/documentation/widgetkit) draws both: the same widget is a complication on the watch face
and a card in the Smart Stack. It wants a widget extension, a small program of its own inside the app, written in Swift. Put its
files into a folder and name the folder in the app's project. The build compiles it, gives it the app's version, signs it, and
puts it into the app and its App Store package. The two Swift files and the C# class below do the same as the Wear OS examples,
with the steps that the app keeps in `IPreferences`:

```xml
<ItemGroup>
  <!-- The widget: a folder of Swift files, the extension -->
  <WatchiousWatchOSExtension Include="Platforms/watchOS/Widgets" />
  <!-- What the app calls to update it -->
  <WatchiousWatchOSHostSource Include="Platforms/watchOS/StepsWidget.swift" />
</ItemGroup>
```

### The widget

`Platforms/watchOS/Widgets/StepsWidget.swift`:

```swift
import SwiftUI
import WidgetKit

@main
struct StepsWidget: Widget {
    var body: some WidgetConfiguration {
        StaticConfiguration(kind: "Steps", provider: StepsProvider()) { entry in
            StepsView(steps: entry.steps)
                .containerBackground(.black, for: .widget)
                // A tap opens the page with this route, whatever the scheme is called.
                .widgetURL(URL(string: "myapp:///week"))
        }
        .configurationDisplayName("Steps")
        .description("Your steps today.")
        .supportedFamilies([.accessoryCircular, .accessoryCorner, .accessoryInline, .accessoryRectangular])
    }
}

struct StepsEntry: TimelineEntry {
    let date: Date
    let steps: Int
}

struct StepsProvider: TimelineProvider {
    func placeholder(in context: Context) -> StepsEntry {
        StepsEntry(date: .now, steps: 4200)
    }

    func getSnapshot(in context: Context, completion: @escaping (StepsEntry) -> Void) {
        completion(today())
    }

    // The app asks for a new one when the steps change.
    func getTimeline(in context: Context, completion: @escaping (Timeline<StepsEntry>) -> Void) {
        completion(Timeline(entries: [today()], policy: .never))
    }

    private func today() -> StepsEntry {
        let store = UserDefaults(suiteName: "group.com.example.myapp")
        return StepsEntry(date: .now, steps: store?.integer(forKey: "steps") ?? 0)
    }
}

struct StepsView: View {
    let steps: Int
    @Environment(\.widgetFamily) private var family

    var body: some View {
        switch family {
        case .accessoryCircular:
            Gauge(value: min(Double(steps), 10_000), in: 0...10_000) {
                Image(systemName: "figure.walk")
            } currentValueLabel: {
                Text("\(steps)")
            }
            .gaugeStyle(.accessoryCircular)
        case .accessoryCorner:
            Image(systemName: "figure.walk")
                .widgetLabel { Text("\(steps) steps") }
        default:
            // The line on the watch face, and the card in the Smart Stack.
            Label("\(steps) steps", systemImage: "figure.walk")
        }
    }
}
```

- **In other languages:** a `Localizable.xcstrings` in the folder translates the texts. Files such as pictures go into the
  extension too, and colors and images in an `Assets.xcassets`.
- **More than one widget:** a [`WidgetBundle`](https://developer.apple.com/documentation/widgetkit/widgetbundle) in the same
  folder has the `@main` instead.

### What the app gives it

The extension runs without the app and can't read its files. Both can read what is in an App Group, so the same file is in
`Platforms/watchOS/Entitlements.plist` and in `Platforms/watchOS/Widgets/Entitlements.plist`:

```xml
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>com.apple.security.application-groups</key>
    <array>
        <string>group.com.example.myapp</string>
    </array>
</dict>
</plist>
```

WidgetKit has no C# API, so the app writes the steps with a few lines of Swift, `Platforms/watchOS/StepsWidget.swift`:

```swift
import Foundation
import WidgetKit

@_cdecl("steps_widget_show")
public func showStepsWidget(_ steps: Int32) {
    UserDefaults(suiteName: "group.com.example.myapp")?.set(Int(steps), forKey: "steps")
    WidgetCenter.shared.reloadTimelines(ofKind: "Steps")
}
```

And `Platforms/watchOS/StepsWidget.cs` calls it:

```csharp
using System.Runtime.InteropServices;

namespace MyWatchApp;

public static partial class StepsWidget
{
    [LibraryImport("__Internal", EntryPoint = "steps_widget_show")]
    public static partial void Show(int steps);
}
```

A page then writes `StepsWidget.Show(Steps.Today)` between `#if WATCHOS` and `#endif` after a change.

- ⚠️ **App Store Connect wants a reason for the App Group's `UserDefaults`:** `1C8F.1` for
  `NSPrivacyAccessedAPICategoryUserDefaults`, in a `PrivacyInfo.xcprivacy` in `Platforms/watchOS` and in another one in the
  extension's folder ([Apple](https://developer.apple.com/documentation/bundleresources/describing-use-of-required-reason-api)).
- **How often it changes:** as often as the app likes while it is on the screen. In the background, the watch allows [a limited
  number of updates a day](https://developer.apple.com/documentation/widgetkit/keeping-a-widget-up-to-date). Give the timeline
  several entries when you know what comes, and it needs none.

### On a real Apple Watch and in the App Store

- ⚠️ **The extension has an App ID and a provisioning profile of its own.** Its identifier is the watch app's with the folder's
  name after it, such as `com.example.myapp.watchkitapp.Widgets`. On developer.apple.com, register the App Group, and add it to
  both App IDs. The build finds the profile on the Mac as it does the app's
  ([signing](../README.md#signing-for-an-apple-watch)). `WatchiousExtensionProvision` names one instead, and with
  `WatchiousAutomaticProvisioning=true` Xcode makes it.
- ⚠️ **No App Intents:** a button in a widget and a widget that the user configures need metadata that only Xcode's own build
  writes. Build such an extension in Xcode, and name its `.appex` instead of the folder, with its `Entitlements`.
- The preview and [live mode](../README.md#preview-inspector-and-live-mode) don't show widgets. In the simulator, press the
  crown and turn it to see the Smart Stack.

What else the item can say: [the SDK's README](../src/Watchious.Sdk/README.md#widget-extensions-on-watchos). Complications and
cards from C#, without Swift, are planned: https://github.com/Kebechet/Watchious/issues/61 and
https://github.com/Kebechet/Watchious/issues/62.

## Where the two watches differ

- ⚠️ **A notification at a time comes up to an hour late on Wear OS**, unless the project sets
  [`WatchiousExactAlarms`](../README.md#watch-apis). An Apple Watch is on time.
- **After a restart of the watch**, scheduled notifications still come on both. On Wear OS, one whose time came while the watch
  was off comes once it is on again.
- **With the wrist down**, both watches keep showing the app on a dimmed screen, and end that on their own terms ([the always-on
  screen](../README.md#the-always-on-screen)). Only a session or a workout keeps the app running.
- **Background tasks** run when the watch likes. watchOS allows a few seconds, and few runs an hour. Android allows about ten
  minutes. A repeating task runs every 15 minutes at the most.
- **A push** has actions on an Apple Watch. On Wear OS the app shows it itself to have them ([push
  notifications](../README.md#push-notifications)).
- **A session** ends by itself on an Apple Watch, after 10 minutes to an hour. On Wear OS it runs until the app stops it.
