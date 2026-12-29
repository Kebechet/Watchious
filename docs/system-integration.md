# Outside the app's pages: complications, Tiles, watch faces, controls, notifications and background work

What a Watchious app can show and do while its own pages aren't on the screen, on both watches, as of December 2026. The table
says what works today, and what to do about the rest.

- **C#:** a service of Watchious, the same code for both watches.
- **Own code:** no service yet, but the app's own code can do it with the platform's API.
- **No way yet:** a Watchious app can't have it. The issue says what is planned.

| | Apple Watch | Wear OS | Planned |
|---|---|---|---|
| Complication | **C#:** [`Kebechet.Watchious.Glance`](#complications) | **C#:** the same | |
| Tile on Wear OS, card in the Smart Stack of an Apple Watch | **C#:** [a card](#cards). **Own code** for one that looks different: a widget in Swift ([example](#a-widget-of-your-own-on-an-apple-watch)) | **C#:** the same. **Own code** for one that looks different: a service in C# ([example](#a-tile-of-your-own-on-wear-os)) | |
| Wear Widget on Wear OS 7 | Apple has none | **No way yet** in C#: [Wear Widgets](https://developer.android.com/training/wearables/widgets) are written in Kotlin, and nuget.org has no binding. A Tile still works there | |
| Watch face | Apple allows none | **From the project:** [a face](#a-watch-face-for-wear-os) in Google's Watch Face Format, from Wear OS 6 on. No C# can draw one | |
| Something that goes on: the icon on the watch face | A workout or a [session](../README.md#watch-apis) keeps the app itself on the screen | **C#:** workouts and `IRuntimeSession` show an ongoing activity. **Own code** for any other ([example](#an-ongoing-activity-on-wear-os)) | |
| Live Activity | The watch shows those of the iPhone app by itself, and [a tap can open the watch app](#live-activities-of-the-iphone-app). watchOS has no API to start one | Live Updates on Wear OS 7: **own code**, not tried with Watchious | |
| Notification, now or at a time | **C#:** `ILocalNotifications` | **C#:** the same | |
| Buttons and answers on a notification | **C#:** `ConfigureNotifications` and `INotificationHandler` | **C#:** the same | |
| A notification that looks different | **C#:** [a `NotificationView`](../README.md#watch-apis) for each category | **No way yet:** Wear OS draws them all itself | |
| Push notification | **C#:** [`Kebechet.Watchious.Push`](../README.md#push-notifications) | **C#:** the same | |
| Work in the background, such as a sync | **C#:** `IBackgroundTasks` | **C#:** the same | |
| Downloads and uploads that outlive the app | **C#:** `IBackgroundTransfers` | **C#:** the same | |
| Running on with the wrist down | **C#:** `IRuntimeSession`, the [location](../README.md#location), or a workout of [`Kebechet.Watchious.Health`](../README.md#phone-messaging-health-and-push-notifications) | **C#:** the same | |
| Alarm | **C#:** `IRuntimeSession` with `SmartAlarm` | **C#:** the same | |
| Siri, the Shortcuts app and the Action button | **C#:** [`Kebechet.Watchious.AppIntents`](#siri-and-shortcuts), with [workouts for the button](#workouts-on-the-action-button) | **No way yet:** its counterpart, [AppFunctions](https://developer.android.com/ai/appfunctions), is an experimental preview | |
| A button or a switch in the Control Center | **C#:** [a control](#controls-in-the-control-center) | **No way yet** | |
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
| The location with the wrist down | `<WatchiousBackgroundLocation>true</WatchiousBackgroundLocation>`, and the `Location` text | `location` in `UIBackgroundModes` | a foreground service of the type `location` with its permissions |
| A recording with the wrist down | the package `Kebechet.Watchious.Audio`, `<WatchiousBackgroundRecording>true</WatchiousBackgroundRecording>`, and the `Microphone` text | `audio` in `UIBackgroundModes` | a foreground service of the type `microphone` with its permissions |
| Apple's own model ([more](ai.md#apples-own-model)) | the package `Kebechet.Watchious.FoundationModels`, and `<WatchiousEntitlement Include="PrivateCloudCompute" />` | `com.apple.developer.private-cloud-compute` | It has no such model |
| Purchases ([more](../README.md#purchases-and-subscriptions)) | the package `Kebechet.Watchious.InAppBilling` | It needs nothing: each App ID can sell | `com.android.vending.BILLING` |
| Sign in with Apple ([more](../README.md#accounts-of-apple-and-google)) | the package `Kebechet.Watchious.Authentication`, and `<WatchiousEntitlement Include="SignInWithApple" />` | `com.apple.developer.applesignin` | nothing: a Wear OS watch doesn't have it |
| Saved passwords on Wear OS ([more](../README.md#accounts-of-apple-and-google)) | the package `Kebechet.Watchious.Authentication`, and the website in a `[assembly: MetaData]` | an Apple Watch doesn't have it | `asset_statements`, and Google Play services' own activities for the Credential Manager |
| Music with the screen off | the package `Kebechet.Watchious.Media` | `audio` in `UIBackgroundModes` | a foreground service of the type `mediaPlayback` with its permissions |
| Workouts | the package, and the health texts and entitlement that `WATCHIOUS012` names | `workout-processing` in `WKBackgroundModes`, and `com.apple.developer.healthkit` | a foreground service of the type `health` with its permissions |
| Links of the app's own scheme | `<WatchiousUrlScheme>myapp</WatchiousUrlScheme>`, and an `[IntentFilter]` on the `MainActivity` | `CFBundleURLTypes` | the intent filter |
| Links to a website | an `[IntentFilter]` with `AutoVerify = true` on the `MainActivity`, `com.apple.developer.associated-domains` in `Platforms/watchOS/Entitlements.plist`, and a file on the website for each ([Apple](https://developer.apple.com/documentation/bundleresources/entitlements/com.apple.developer.associated-domains), [Google](https://developer.android.com/training/app-links)) | the entitlement | the intent filter |
| A complication, a card | the package, and a `<WatchiousComplication>` or a `<WatchiousGlanceCard>` | an extension in `PlugIns`, and `com.apple.security.application-groups` for it and the app | a service in a process of its own |
| Siri and Shortcuts | the package, and a `<WatchiousAppIntent>` | the Swift for it, and `Metadata.appintents` in the app | nothing: a Wear OS watch doesn't have them |
| A control in the Control Center | the package `Kebechet.Watchious.Glance`, and a `<WatchiousControlWidget>` | the same extension as a complication, with `Metadata.appintents` in it and in the app | nothing: a Wear OS watch doesn't have them |
| A watch face ([more](#a-watch-face-for-wear-os)) | the package `Kebechet.Watchious.Glance`, and a `<WatchiousWatchFace>` | nothing: Apple allows none | the face in the app's assets, `PUSH_WATCH_FACES`, `SET_PUSHED_WATCH_FACE_AS_ACTIVE`, and a receiver |
| A tap on the iPhone app's Live Activity ([more](#live-activities-of-the-iphone-app)) | `<WatchiousLiveActivityRoute>/workout</WatchiousLiveActivityRoute>` | `WKSupportsLiveActivityLaunchAttributeTypes` | nothing |
| A Tile of your own, an ongoing activity | the attributes in the examples below | | the service |
| A widget of your own in Swift | `<WatchiousWatchOSExtension Include="Platforms/watchOS/Widgets" />`, and an App Group in two `Entitlements.plist` | the extension in `PlugIns`, and `com.apple.security.application-groups` for both | |

- Any other key goes into the app's own `Platforms/watchOS/Info.plist`, `Platforms/watchOS/Entitlements.plist` or
  `Platforms/WearOS/AndroidManifest.xml`. The build merges them in, and the app's own keys win
  ([more](../src/Watchious.Sdk/README.md#permissions-and-capabilities)).
- ⚠️ A background mode alone does nothing. watchOS also wants the code that uses it, and App Store review asks what it is for.
- ⚠️ For a real Apple Watch, each entitlement also has to be a capability of the App ID on developer.apple.com.

## Complications

A complication shows something of the app on the watch face, and a tap on it opens the app. With
[`Kebechet.Watchious.Glance`](https://www.nuget.org/packages/Kebechet.Watchious.Glance) it is written once, in C#, for both
watches. A watch lists the complications without starting the app, so their names and types are in the app's project:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.Glance" Version="$(WatchiousVersion)" />
  <WatchiousComplication Include="steps" Title="Steps" Description="Your steps today." Types="ShortText;LongText;RangedValue"
                         Icon="Walk" PreviewText="6,240" PreviewValue="0.6" />
</ItemGroup>
```

What it shows comes from a class of the app. This one shows the steps that the app keeps in `IPreferences`:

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

`StepsComplication.cs`, beside the pages:

```csharp
using Watchious.Controls;
using Watchious.Glance;

namespace MyWatchApp;

public sealed class StepsComplication(Steps steps) : IComplicationProvider
{
    public Task<IReadOnlyList<ComplicationEntry>> GetEntriesAsync(CancellationToken cancellationToken)
    {
        var entry = new ComplicationEntry($"{steps.Today:N0}")
        {
            Title = "Steps",
            LongText = $"{steps.Today:N0} of 10,000 steps",
            Icon = Icon.Walk,
            Value = steps.Today,
            Through = 10_000,
            Route = "/week",
        };
        return Task.FromResult<IReadOnlyList<ComplicationEntry>>([entry]);
    }
}
```

`WatchiousProgram.cs` registers both, with the id from the project:

```csharp
using Microsoft.Extensions.DependencyInjection;
using Watchious.Glance;

builder.Services.AddSingleton<Steps>();
builder.AddComplication<StepsComplication>("steps");
```

And a page, or a background task, says when there is something new to show:

```csharp
Steps.Today += 100;
await Complications.UpdateAsync("steps"); // @inject IComplications Complications
```

The watch keeps what the class returned and shows it without the app. On Wear OS a small process without .NET answers the watch
face, and on an Apple Watch a widget extension that the build makes. Nobody has to write Swift or Kotlin for it.

### Its types

A watch face has places of different kinds, and shows only complications of the types that fit into them. Give yours as many
types as it has something to show for:

| `Types` | What it needs | Apple Watch | Wear OS |
|---|---|---|---|
| `ShortText` | the text, up to about seven letters | the round place, the corner and the line of text | a round place with the text |
| `LongText` | nothing else: without `LongText` it shows the short text | the wide place, the line of text, and a card in the Smart Stack | a wide place |
| `RangedValue` | `Value`, and `From` and `Through` for an empty and a full ring | an open ring with the text, and in the corner a bar | the same, as the watch face draws it |
| `GoalProgress` | `Value` and `Through`. It starts at 0, and may go beyond the goal | a closed ring | a ring of its own from Wear OS 4 on |
| `Icon` | `Icon`, or one of `AppleSymbol`, `MaterialIcon` and `Image` | the icon alone | the icon alone |

- The watch face chooses the color. Of a picture it shows only the shape, so give `Image` one with a transparent background.
- An entry without the `Value` or the icon that its types need fails, and [the error](../README.md#errors) names what is
  missing.

### When it changes

- **The app calls `UpdateAsync`**, or `UpdateAllAsync`. That also works in an [`IBackgroundTask`](../README.md#watch-apis), and
  when [the phone or a server](#from-the-phone-or-a-server) sends something. ⚠️ With the app closed, watchOS allows [a limited
  number of updates a day](https://developer.apple.com/documentation/widgetkit/keeping-a-widget-up-to-date), and Google asks for [no more than one
  in five minutes](https://developer.android.com/training/wearables/complications/exposing-data#push-updates) on average.
- **At a known time**, no update is needed: return several entries, each with the `Start` from which it counts. The watch goes
  on to the next one by itself.
- **Every second**, for a time: `GlanceText.Countdown(end)` and `GlanceText.Elapsed(start)` are texts that the watch
  counts, with a text around them if you like: `Countdown(departure, "Bus in {0}")`.
- **After an update of the app and in another language** the app asks each class again at its next start. A Debug build asks
  them at each start. Until the app has run for the first time, the complication shows `--`.

This one counts down to a bus, and says so when it has left:

```csharp
return
[
    new(GlanceText.Countdown(departure)) { LongText = GlanceText.Countdown(departure, "Bus in {0}"), Icon = Icon.Clock },
    new("--") { LongText = "The bus has left", Icon = Icon.Clock, Start = departure },
];
```

### From the phone or a server

What only the phone or a server knows goes to the watch app as data. The watch runs a handler of the app for it, also while the
app is closed, and the handler does what the app does on a change of its own:

```csharp
using Watchious.Essentials;
using Watchious.Glance;
using Watchious.Messaging;
using Watchious.Push;

namespace MyWatchApp;

public sealed class DepartureFromAfar(IPreferences preferences, IComplications complications) : IPhoneMessageHandler, IPushHandler
{
    public Task OnUserInfoReceivedAsync(IReadOnlyDictionary<string, string> userInfo, CancellationToken cancellationToken) => TakeAsync(userInfo);

    public Task OnReceivedAsync(PushMessage message, CancellationToken cancellationToken) => TakeAsync(message.Data);

    private async Task TakeAsync(IReadOnlyDictionary<string, string> values)
    {
        if (values.TryGetValue("departure", out var departure))
        {
            preferences.Set("departure", departure); // the complication's class reads it
            await complications.UpdateAsync("bus");
        }
    }
}
```

```csharp
using Watchious.Messaging;
using Watchious.Push;

builder.Services.AddPhoneMessageHandler<DepartureFromAfar>(); // the package Kebechet.Watchious.Messaging
builder.Services.AddPushHandler<DepartureFromAfar>();         // the package Kebechet.Watchious.Push
```

- **An Android phone app** sends it with the plugin's `TransferUserInfoAsync` ([phone messages](../README.md#phone-messages)).
  It goes to the watch at once.
- **An iPhone app** has a way of its own for this: iOS takes 50 of these a day to the watch at once, as long as the app has a
  complication on the watch face. Without one, and after those 50, it goes as any other transfer, when it suits iOS. The plugin
  (0.6.5) doesn't have it yet, but the app can use the same session:

  ```csharp
  #if IOS
  var session = WatchConnectivity.WCSession.DefaultSession;
  if (session.RemainingComplicationUserInfoTransfers > 0)
  {
      session.TransferCurrentComplicationUserInfo(
          new NSDictionary<NSString, NSObject>(new NSString("departure"), new NSString(departure)));
      return;
  }
  #endif
  await messaging.TransferUserInfoAsync(new Dictionary<string, object> { ["departure"] = departure });
  ```

- **A server** sends [a push with only data](../README.md#push-notifications). ⚠️ Apple advises two or three an hour at the
  most. On Wear OS one with high priority comes at once, but [Google lowers the
  priority](https://firebase.google.com/docs/cloud-messaging/android-message-priority) of an app whose messages often show no
  notification.
- **Send a time, not a length:** "leaves at 15:30" is still right when it comes later, and "in 5 minutes" isn't.
- In the preview, "Send" under "Phone" does the same: choose "User info", and write `{ "departure": "2026-12-27T15:30:00Z" }`.
- The Counter sample's "Break" works this way: "Break on the watch" in the [phone
  sample](https://github.com/Kebechet/Watchious/tree/main/samples/Watchious.Samples.Phone) starts it.

### In other languages

The names are in the project once more for each [language of the app](../README.md#localization). The texts of the entries come
from the app's own resources, as on its pages.

```xml
<WatchiousComplication Include="steps" Language="de" Title="Schritte" Description="Deine Schritte heute." PreviewText="6.240" />
```

### Trying it

- **The preview** and [live mode](../README.md#preview-inspector-and-live-mode) have a part "Watch face" beside the watch. It
  shows each complication in the places of its types, and a click on one is a tap.
- **On a watch**, run the app once, press long on the watch face, and edit it. On Wear OS
  [the run can do it](#working-on-complications-and-cards). ⚠️ Live mode's app on the watch has no complications.
- **In the simulator**, the Smart Stack shows a `LongText`: press the crown, turn it until the end of the stack, and tap "Edit"
  and "+".

### On a real Apple Watch and in the App Store

- ⚠️ **The build adds an extension with an App ID and a provisioning profile of its own.** It is called
  `<ApplicationId>.watchkitapp.Glance`. On developer.apple.com, register it and the App Group `group.<ApplicationId>`,
  through which the app gives it the entries, and add the group to both App IDs. The property `WatchiousGlanceGroup` takes
  another group.
- The build finds the profile on the Mac as it does the app's ([signing](../README.md#signing-for-an-apple-watch)), or takes the
  one that `WatchiousGlanceProvision` names. With `WatchiousAutomaticProvisioning=true` Xcode makes it.

### What it can't do

- **Photos and pictures in color, and a complication that the user sets up:** take the platform's own API. On Wear OS that is a
  [`ComplicationDataSourceService`](https://developer.android.com/training/wearables/complications/exposing-data) in C#, a
  `[Service]` like [the Tile](#a-tile-of-your-own-on-wear-os) below. The package brings Google's library for it. On an Apple Watch it is [a
  widget in Swift](#a-widget-of-your-own-on-an-apple-watch).
- ⚠️ **An app with an `Application` class of its own** in C# (`[Application]`) starts for each request of the watch face, since
  Android creates that class in every process and it needs .NET.

## Cards

A card is a Tile on Wear OS, one swipe from the watch face, and in the Smart Stack of an Apple Watch. With the same package,
[`Kebechet.Watchious.Glance`](https://www.nuget.org/packages/Kebechet.Watchious.Glance), the app says once in C# what is on it, and each
watch draws it in its own style. As with a complication, the app's project has what the watch's list shows:

```xml
<ItemGroup>
  <WatchiousGlanceCard Include="steps" Title="Steps" Description="Your steps and your week." Icon="Walk"
                       PreviewText="6,240" PreviewValue="0.6" />
</ItemGroup>
```

And a class of the app what the card shows. `StepsCard.cs`:

```csharp
using Watchious.Controls;
using Watchious.Glance;

namespace MyWatchApp;

public sealed class StepsCard(Steps steps) : IGlanceCardProvider
{
    public Task<IReadOnlyList<GlanceCard>> GetCardsAsync(CancellationToken cancellationToken)
    {
        var card = new GlanceCard("Steps")
        {
            Icon = Icon.Walk,
            Value = steps.Today,
            Through = 10_000,
            ValueText = $"{steps.Today:N0}",
            Body = "of 10,000",
            Buttons = [new GlanceButton("Week", "/week") { Icon = Icon.Calendar }],
            Route = "/",
        };
        return Task.FromResult<IReadOnlyList<GlanceCard>>([card]);
    }
}
```

`WatchiousProgram.cs` registers it with the id from the project:

```csharp
builder.AddGlanceCard<StepsCard>("steps");
```

`IGlanceCards.UpdateAsync("steps")` gives the watch what is new, wherever the app calls it. Several cards with a `Start` each, texts that
count, news from the phone or a server and the names in other languages work [as for complications](#when-it-changes). A card and a
complication may have the same id.

### What is on it

| | What it needs | Room |
|---|---|---|
| A ring | `Value`, with `From` and `Through`, and the texts `ValueText` and `Body` beside it | |
| A text | `Body` | four lines on Wear OS, two on an Apple Watch |
| Rows | `Rows` of a `GlanceRow` with a text, and if you like an icon and a value | three; on an Apple Watch as many as fit with the user's text size |
| Buttons, with each of them | `Buttons` of a `GlanceButton` with a text, a route, and if you like an icon | two |

- **A button opens a page**, and so does a tap beside the buttons: the card's `Route`. ⚠️ A card can't run the app's code without opening it.
- With an icon a button shows only that, and a screen reader says its text.
- Without any of these the card shows its title and its icon.

### When an Apple Watch shows it by itself

An Apple Watch sorts its Smart Stack by what is of use now, and may show a card there that the user hasn't added. `RelevantWhen` says when
that is, the most important first:

```csharp
new GlanceCard("Bus home")
{
    Body = GlanceText.Countdown(departure, "Leaves in {0}"),
    RelevantWhen =
    [
        GlanceRelevance.Between(departure.AddMinutes(-20), departure, GlancePriority.High),
        GlanceRelevance.AtWork,
    ],
}
```

| `GlanceRelevance` | When | What the app needs |
|---|---|---|
| `Between` | From one moment to another. `GlancePriority.High` is for what is in the user's calendar or wants something of them, `Low` for what only tells something | nothing |
| `WithHeadphones` | While headphones are connected | nothing |
| `Near`, `AtHome`, `AtWork`, `AtSchool`, `DuringCommute` | Near a place of the app's, or at one that the watch has learned | `UsesLocation="true"` on the `<WatchiousGlanceCard>`, a `<WatchiousUsageDescription Include="Location" />`, and the user's permission, which [the app asks for](../README.md#location) |
| `DuringWorkout` | During a workout | the user's permission to read workouts from [Health](../src/Watchious.Health/README.md) |
| `AtWakeUp`, `AtBedtime` | Around the times at which the user gets up and goes to bed | the user's permission to read their sleep from Health |

- **The watch decides.** It can use only a part of what the app says, and it doesn't tell the app
  ([Apple](https://developer.apple.com/documentation/widgetkit/widget-suggestions-in-smart-stacks)). Without the permission, a place or a
  workout has no effect.
- ⚠️ **With `UsesLocation`** the watch asks the user once more, whether the app's widgets may know the location too. Set it only for a card
  that needs it.
- **All cards of a provider count at once**, also the ones with a later `Start`.
- **To try it,** turn on "WidgetKit Developer Mode" in Settings > Developer on the watch, as the watch otherwise limits how often it shows
  a card. The preview says under each card when the watch would show it.
- **On Wear OS** it does nothing: the order of the Tiles is the user's.

### The picture in Wear OS's list of Tiles

Google Play [asks for a picture of each Tile](https://developer.android.com/docs/quality-guidelines/wear-app-quality) that the watch shows
while the user picks one. The build draws it, in each language: the title, the icon, `PreviewText`, and a ring with `PreviewValue`. For
another one, such as a screenshot of the Tile with rows, name one of the app's images, 400 x 400 pixels: `PreviewImage="steps_tile"`.

### Trying it

- **The preview** and [live mode](../README.md#preview-inspector-and-live-mode) have a part "Tiles and Smart Stack" beside the watch, where a
  click on a card or a button is a tap.
- **On Wear OS**, run the app once, swipe left on the watch face until the last Tile, and add the app's, or let
  [the run do it](#working-on-complications-and-cards). ⚠️ The watch asks for a Tile about every 20 seconds at the most, so after several
  updates in a row it shows the last one a moment later.
- **On an Apple Watch**, press the crown, turn it until the end of the Smart Stack, and tap "Edit" and "+". ⚠️ The card is in the same
  extension as the complications, so a real watch needs [the same App ID, App Group and
  profile](#on-a-real-apple-watch-and-in-the-app-store).

A card that looks different is the platform's own: [a Tile in C#](#a-tile-of-your-own-on-wear-os), and [a widget in
Swift](#a-widget-of-your-own-on-an-apple-watch).

## Working on complications and cards

To see a change, nobody has to build the app, install it and edit the watch face each time:

1. **The preview** shows both beside the watch, and a click is a tap: each complication under "Watch face" in the places of its types, and
   each card under "Tiles and Smart Stack", as a Tile and as a card of the Smart Stack. ‹, › and the slider go through the entries, so a
   countdown or a ring shows as it will be then. With `dotnet watch -f net10.0`, a change to the C# class shows at once.
2. **On Wear OS**, a run can put it on the watch, a real one or an emulator:

   ```bash
   dotnet build -t:Run -f net10.0-android -p:WatchiousShowTile=steps
   dotnet build -t:Run -f net10.0-android -p:WatchiousShowComplication=steps -p:WatchiousComplicationSlot=2
   ```

   - The first adds the app's Tile to the watch's Tiles and shows it. The second puts the complication on the watch face that is on the
     watch, in place of what was in the slot there. ⚠️ Each watch face numbers its slots itself. Without the property it is slot 0.
   - The name is the `Include` of the item, or the class of [a service of your own](#a-tile-of-your-own-on-wear-os), such as `StepsTile`.
   - A complication has the first of its `Types` there. `-p:WatchiousComplicationType=RangedValue` takes another one.
   - ⚠️ `dotnet run` doesn't do this.
3. **On an Apple Watch**, put it on the watch face or into the Smart Stack once, by hand. A Debug build asks the app's C# for new entries at
   every start, so from then on each run shows the change. [A widget in Swift](#a-widget-of-your-own-on-an-apple-watch) isn't C#, and a
   launch argument asks it for a new timeline:

   ```bash
   dotnet build -t:Run -f net10.0-watchos -p:WatchiousLaunchArguments=--watchious-reload-widgets
   ```
4. **What a watch really has** the [inspector](../README.md#preview-inspector-and-live-mode) shows: the entries that the app on it has
   stored, with the times. "Update all" asks the app's classes again.

## Siri and Shortcuts

"Add steps in MyWatchApp" can do something with the app without a look at it. With
[`Kebechet.Watchious.AppIntents`](https://www.nuget.org/packages/Kebechet.Watchious.AppIntents), Siri, the Shortcuts app and the
Action button of an Apple Watch run the app's C#, also while the app is closed. Apple calls it an
[App Intent](https://developer.apple.com/documentation/appintents). A watch lists an app's intents without starting the app, so their
names are in the app's project:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.AppIntents" Version="$(WatchiousVersion)" />
  <WatchiousAppIntent Include="add_steps" Title="Add 100 steps" Description="Adds 100 steps to today's."
                      Phrases="Add steps in {app};Add 100 steps in {app}" Icon="Walk" />
  <WatchiousAppIntent Include="show_week" Title="Show the week" Phrases="Show my week in {app}" Icon="Calendar" OpensApp="true" />
</ItemGroup>
```

What it does is a class of the app. This one uses the `Steps` [from above](#complications):

```csharp
using Watchious.AppIntents;
using Watchious.Glance;

namespace MyWatchApp;

public sealed class AddSteps(Steps steps, IComplications complications) : IAppIntent
{
    public async Task<AppIntentResult> PerformAsync(CancellationToken cancellationToken)
    {
        steps.Today += 100;
        await complications.UpdateAsync("steps");
        return new AppIntentResult($"That makes {steps.Today:N0} steps today.");
    }
}
```

One with `OpensApp="true"` brings the app to the screen first, and can open a page:

```csharp
using Watchious.AppIntents;

namespace MyWatchApp;

public sealed class ShowWeek : IAppIntent
{
    public Task<AppIntentResult> PerformAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(new AppIntentResult { Route = "/week" });
    }
}
```

`WatchiousProgram.cs` registers them, with the ids from the project:

```csharp
using Watchious.AppIntents;

builder.AddAppIntent<AddSteps>("add_steps");
builder.AddAppIntent<ShowWeek>("show_week");
```

### What the user sees and says

- **`Title`** is its name in the Shortcuts app, and `Description` says there what it does.
- **`Phrases`**, separated by `;`, are what the user says to Siri, and `{app}` is the app's name, which each has to have once. The app's
  shortcuts are there as soon as it is installed, without a start of the app. An intent without `Phrases` is only an action in the Shortcuts
  app, with which the user makes shortcuts. ⚠️ An app can have
  [ten with phrases](https://developer.apple.com/design/human-interface-guidelines/app-shortcuts) at the most.
- **`Icon`** is one of `Watchious.Controls.Icon`, and `AppleSymbol` any other [SF Symbol](https://developer.apple.com/sf-symbols/). One with
  `Phrases` needs it.
- **What Siri says** is the `Dialog` of the `AppIntentResult`, in the user's language and complete: the user may not look at the watch. When
  it can't be done, throw an `AppIntentException` with what the user should hear. Any other exception goes to the app's
  [error handler](../README.md#errors), and Siri says only that something went wrong.

In [another language of the app](../README.md#localization) the project has the texts once more. Each phrase translates the one in the
same place:

```xml
<WatchiousAppIntent Include="add_steps" Language="de" Title="100 Schritte dazu" Phrases="Schritte in {app} dazu;100 Schritte in {app} dazu" />
```

### While it runs

The watch starts a closed app for it, with all of its services. Each run has a scope of its own, and its class is created anew. It doesn't
run on the thread that draws the pages, so a page that shows the same data updates itself through `InvokeAsync`, as after any other
event.

⚠️ The watch gives it [30 seconds](https://developer.apple.com/documentation/appintents/longrunningintent). One without `OpensApp` runs in the
background and ends then. With `OpensApp` the C# goes on, but the watch takes the intent for failed. That happens when the user is slow to
answer a question, such as the one for a permission.

### Workouts on the Action button

An Apple Watch Ultra has a button of its own for what its user does most, which they choose in Settings > Action Button. An app that records
workouts is in the list there, before its first start, when one of its intents has `ActionButton="StartWorkout"`:

```xml
<ItemGroup>
  <WatchiousAppIntent Include="start_run" Title="Start run" Description="Records an outdoor run." OpensApp="true" ActionButton="StartWorkout" />
  <WatchiousAppIntent Include="mark_lap" Title="Mark lap" />
  <WatchiousAppIntent Include="pause_workout" Title="Pause workout" ActionButton="PauseWorkout" />
  <WatchiousAppIntent Include="resume_workout" Title="Resume workout" ActionButton="ResumeWorkout" />
</ItemGroup>
```

Its class starts the workout, here with [`Kebechet.Watchious.Health`](../src/Watchious.Health/README.md), and says what the next press does:

```csharp
using Kebechet.Types.Health.Enums;
using Watchious.AppIntents;
using Watchious.Health;

namespace MyWatchApp;

public sealed class StartRun(IHealthService health, IActionButton actionButton) : IAppIntent
{
    public async Task<AppIntentResult> PerformAsync(CancellationToken cancellationToken)
    {
        await health.Activity.Start(ActivityType.Running);
        await actionButton.SetNextActionAsync("mark_lap");
        return new AppIntentResult { Route = "/workout" };
    }
}
```

| Press | Runs |
| --- | --- |
| The Action button, before a workout | the intent with `StartWorkout`. With several of them the user chooses one in Settings, by its `Title` and `Description` |
| The Action button, during a workout | the intent that `IActionButton.SetNextActionAsync` named last. Call it wherever a workout starts, on a page too |
| The Action button and the side button together | the ones with `PauseWorkout` and `ResumeWorkout`. Without them the watch ignores this press |

- ⚠️ **Ask for Health before the first press.** For an app that has never asked for any type of data in Health, the watch
  [only opens the app](https://developer.apple.com/documentation/appintents/actionbuttonarticle) and doesn't run the intent.
- ⚠️ **Start the workout first,** and ask or load anything else afterwards: after 30 seconds the watch shows an error.
- **Apple's guidelines** want [names of at most three words that begin with a verb](https://developer.apple.com/design/human-interface-guidelines/action-button),
  and no end of the workout with another press.

Watches without the button do nothing here, and neither does Wear OS. Anything else of the app comes onto the button as a
[control](#controls-in-the-control-center).

### Trying it

- **The preview** and [live mode](../README.md#preview-inspector-and-live-mode) of an Apple Watch have a part "Siri and Shortcuts" beside the
  watch: a click runs the C#, and below it stands what Siri would say. ⚠️ Live mode's app on the watch has no intents.
- **On an Apple Watch**, install the app and open the Shortcuts app, or say a phrase to Siri.
- **In a test**, create the class and call its `PerformAsync`.

### What it can't do

- **Ask for a value**, such as "Add 300 steps". Write such an intent in Swift, in a file of `Platforms/watchOS`: the build makes for it what
  the watch reads, as it does for Watchious's own. ⚠️ An app has only one `AppShortcutsProvider`, so with one in the app's Swift no
  `<WatchiousAppIntent>` can have `Phrases`.
- **Run on Wear OS.** Nobody runs the classes there, and the items do nothing.

## Controls in the Control Center

A control is a button or a switch of the app in the Control Center of an Apple Watch. The user can also put it
[into the Smart Stack, or on the Action button of an Apple Watch Ultra](https://developer.apple.com/videos/play/wwdc2025/334/). It is in
the same package as the complications and the cards, and the app's project names each one:

```xml
<ItemGroup>
  <WatchiousControlWidget Include="week" Title="Week" Description="Shows your week." Icon="Calendar" Route="/week" />
  <WatchiousControlWidget Include="add_steps" AppIntent="add_steps" />
  <WatchiousControlWidget Include="reminders" Title="Reminders" Icon="Bell" OffAppleSymbol="bell.slash.fill" IsToggle="true" />
</ItemGroup>
```

| It has | What a tap does | What the app writes |
|---|---|---|
| `Route` | It opens this page | nothing |
| `AppIntent` | It runs the [`WatchiousAppIntent`](#siri-and-shortcuts) with this id, also while the app is closed | the class of the intent |
| `IsToggle="true"` | It turns something on or off, without opening the app | a class that knows the state and changes it |

The class of a toggle. `RemindersToggle.cs`:

```csharp
using Watchious.Essentials;
using Watchious.Glance;

namespace MyWatchApp;

public sealed class RemindersToggle(IPreferences preferences) : IControlToggle
{
    public Task<bool> GetIsOnAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(preferences.Get("reminders", false));
    }

    public Task SetIsOnAsync(bool isOn, CancellationToken cancellationToken)
    {
        preferences.Set("reminders", isOn);
        return Task.CompletedTask;
    }
}
```

`WatchiousProgram.cs` registers it with the id from the project:

```csharp
builder.AddControlToggle<RemindersToggle>("reminders");
```

- **When the app itself changes the state**, such as with a switch on its settings page, `IControlToggles.UpdateAsync("reminders")` tells the
  watch. After a tap in the Control Center nobody has to call it.
- **An open page** hears of a tap only from the app's own code, such as an event of the service that keeps the state. The class doesn't run on
  the thread that draws the pages.
- ⚠️ **Before the app has run once**, a toggle shows that it is off. Choose what it stands for so that this is true.

### What the user sees

- **The icon** is often all that the watch shows: `Icon`, one of `Watchious.Controls.Icon`, or `AppleSymbol`, any other
  [SF Symbol](https://developer.apple.com/sf-symbols/). ⚠️ Other pictures aren't possible in a control.
- **A toggle that is off** can have another one, `OffIcon` or `OffAppleSymbol`.
- **`Title` and `Description`** stand in the watch's list of controls. One with an `AppIntent` takes over the intent's, with its icon and its
  translations, unless it has its own.
- **In another language** the project has the texts once more: `<WatchiousControlWidget Include="week" Language="de" Title="Woche" />`.

### Trying them

- **The preview** of an Apple Watch has the toggles in a part "Control Center" beside the watch, where a click is a tap. A control with an
  `AppIntent` does the same as the button of the intent under "Siri and Shortcuts", and one with a `Route` opens the page.
- **On an Apple Watch**, press the side button, scroll to the end of the Control Center, and tap "Edit" and "+"
  ([Apple's guide](https://support.apple.com/guide/watch/use-control-center-apd06bc15da1/watchos)). ⚠️ The controls are in the same extension
  as the complications, so a real watch needs [the same App ID, App Group and profile](#on-a-real-apple-watch-and-in-the-app-store).
- **In a test**, create the class of the toggle and call its two methods.

A control can't ask the user for a value, nor show a text of the app's, such as a number. Write such a one in Swift, in
[an extension of your own](#a-widget-of-your-own-on-an-apple-watch). On Wear OS the items do nothing.

## A watch face for Wear OS

Wear OS 6 and later install a watch face together with your app, and the user finds it among the watch's other faces. A face has no code, in C#
or any other language: the watch draws it from an XML file in Google's [Watch Face
Format](https://developer.android.com/training/wearables/wff). With
[`Kebechet.Watchious.Glance`](https://www.nuget.org/packages/Kebechet.Watchious.Glance), the build makes the face from a folder of the app's
project. Apple lets no app make a face.

```xml
<ItemGroup>
  <WatchiousWatchFace Include="Platforms/WearOS/WatchFace" Title="Steps" />
</ItemGroup>
```

The folder has the layout of Android's resources:

| File | What it is |
|---|---|
| `raw/watchface.xml` | the face |
| `drawable/preview.png` | its picture in the watch's list of faces, 450 pixels wide and high |
| any other in `drawable`, `font` or `values` | a picture, a font or a text that the face names |

This face has the time, and below it the complication `steps` from [above](#complications). `Platforms/WearOS/WatchFace/raw/watchface.xml`:

```xml
<?xml version="1.0" encoding="utf-8"?>
<WatchFace width="450" height="450">
  <Metadata key="CLOCK_TYPE" value="DIGITAL" />
  <Scene backgroundColor="#FF000000">
    <DigitalClock x="25" y="110" width="400" height="130">
      <TimeText x="0" y="0" width="400" height="130" format="hh:mm" align="CENTER">
        <Font family="SYNC_TO_DEVICE" size="120" color="#FFFFFFFF" />
      </TimeText>
    </DigitalClock>
    <ComplicationSlot slotId="0" x="150" y="260" width="150" height="150" supportedTypes="SHORT_TEXT EMPTY">
      <BoundingOval x="0" y="0" width="150" height="150" />
      <DefaultProviderPolicy primaryProvider="steps" primaryProviderType="SHORT_TEXT"
                             defaultSystemProvider="STEP_COUNT" defaultSystemProviderType="SHORT_TEXT" />
      <Complication type="SHORT_TEXT">
        <PartText x="0" y="50" width="150" height="50">
          <Text align="CENTER">
            <Font family="SYNC_TO_DEVICE" size="40" color="#FFFFFFFF">
              <Template>%s<Parameter expression="[COMPLICATION.TEXT]" /></Template>
            </Font>
          </Text>
        </PartText>
      </Complication>
      <Complication type="EMPTY" />
    </ComplicationSlot>
  </Scene>
</WatchFace>
```

- **A complication of the app** is in the face from the start when `primaryProvider` or `secondaryProvider` has its id, the `Include` of its
  `<WatchiousComplication>`. The build writes Android's name for it, and checks that it has the type. The user can still choose another one,
  and a tap on it opens its page, as on every face.
- **`defaultSystemProvider`** is one of [the watch's own](https://developer.android.com/training/wearables/wff/complication/default-provider-policy),
  and has to be there too.
- **What a face can draw**, such as hands, pictures, the weather and the user's choice of colors, is in
  [Google's reference](https://developer.android.com/reference/wear-os/wff/watch-face). `<Variant mode="AMBIENT" … />` is how it looks on the
  always-on screen.
- **The picture** can be a screenshot. Until you have one, any picture will do:
  `adb exec-out screencap -p > Platforms/WearOS/WatchFace/drawable/preview.png`
- **In another language** the title is in the project once more, with the same folder:
  `<WatchiousWatchFace Include="Platforms/WearOS/WatchFace" Language="de" Title="Schritte" />`. Texts inside the face are Android's:
  `values/strings.xml` and `values-b+de/strings.xml`.
- **`FormatVersion`** is 4 by default, the version of Wear OS 6. With `FormatVersion="5"` a face can use what came with Wear OS 7, and only
  watches from Wear OS 7 on have it.

An app with a face works on older watches as before. They just don't have the face.

### When the app puts it on the watch

The watch only lists the face. For a button "Use this face", `WatchiousProgram.cs` has:

```csharp
builder.AddWatchFace();
```

A page then asks for `IWatchFace`:

```razor
@page "/watch-face"
@using Watchious.Glance
@inherits PageBase
@inject IWatchFace WatchFace

<List>
    @if (hasRefused)
    {
        <Label>Press long on the watch face and pick "Steps".</Label>
    }
    else if (state is WatchFaceState.NotInstalled or WatchFaceState.Installed)
    {
        <Button Text="Use this face" OnClick="UseAsync" />
    }
</List>

@code {
    private WatchFaceState state;
    private bool hasRefused;

    protected override async Task OnInitializedAsync()
    {
        state = await WatchFace.GetStateAsync();
    }

    private async Task UseAsync()
    {
        var isActive = await WatchFace.ActivateAsync();
        hasRefused = !isActive;
        state = await WatchFace.GetStateAsync();
    }
}
```

- `ActivateAsync` asks the user first. It returns false after a no.
- ⚠️ **It works once.** Wear OS lets an app do this a single time after its installation. Later it returns false as well, and the user has to
  pick the face.
- A user who removed the face from the watch gets it back with `ActivateAsync`, and in no other way.
- The state is `NotSupported` before Wear OS 6 and on an Apple Watch, where `ActivateAsync` throws a `FeatureNotSupportedException`.

### Updates and the app's key

- **An update of the app updates the face** on the watch too, if the face has changed. Nobody has to open the app for it, and the active face
  stays the active one. If the app had no face before, the update brings it.
- ⚠️ **Keep the key that signs your builds.** The face in the app is signed with it as well, and a watch takes a new version of a face only with
  the same key. With Google Play that is your upload key. After a change of the key the app updates as always, but its face stays the old one
  until the user removes it or the app.

### The check at build time

Wear OS takes only faces that Google's [validator](https://developer.android.com/training/wearables/watch-face-push#validation) has accepted, and
the build runs it. A mistake in the face is an error of the build, [`WATCHIOUS047`](troubleshooting.md#watchious047).

The first build downloads the validator (9 MB) into `.watchious` in your user folder. For a computer without internet, or for a newer version,
give the build a copy:

```xml
<PropertyGroup>
  <WatchiousWatchFaceValidator>tools/validator-push-cli-1.1.0-alpha01.jar</WatchiousWatchFaceValidator>
</PropertyGroup>
```

### Trying the face

- **On Wear OS 6 or later**, a real watch or an emulator, run the app, press long on the watch face, and pick the app's. From then on
  each run shows the changed face.
- **The preview** doesn't draw the face. There the state is `Installed`, and `ActivateAsync` makes it `Active`, or returns false when the
  permissions are denied in the simulation.
- **The complications in it** show `--` until the app has run once.

### What a face can't be

- **C# or Razor**, also not in a part of it. What the app knows gets onto the face through its complications, and a tap can only open something.
- **More than one.** Wear OS takes one face from an app.
- **A face without an app.** One that you want to publish on its own goes to Google Play as [an app of its
  own](https://developer.android.com/training/wearables/wff/setup), which Watchious doesn't build.

⚠️ Google describes this way for apps that offer watch faces. We haven't found what Google Play's review says about it, and no app made with
Watchious has gone through the review with a face yet.

## Live Activities of the iPhone app

An Apple Watch shows the Live Activities of your iPhone app in the Smart Stack without any code in the watch app. A tap on one offers to open
the iPhone app. Name a page in the watch app's project, and the tap opens this page of the watch app instead:

```xml
<PropertyGroup>
  <WatchiousLiveActivityRoute>/workout</WatchiousLiveActivityRoute>
</PropertyGroup>
```

- The watch app has to be the iPhone app's companion (`WatchiousCompanionAppBundleIdentifier`,
  [With an iPhone app](shipping.md#with-an-iphone-app)).
- **Only some of them.** Without more, this is for all Live Activities of the iPhone app. To limit it, name the Swift types that conform to
  `ActivityAttributes`: `<WatchiousLiveActivity Include="RunAttributes" />`.
- **Another page for each.** The watch app isn't told which Live Activity it was. One that has a link opens the link's page
  ([routes](../README.md#opening-a-page-from-outside-the-app)): in the iPhone app's widget extension, `.widgetURL(URL(string: "myapp://run/7"))`.
- **Its look** comes from the iPhone app's widget extension too. The watch takes the small parts of the Dynamic Island, unless the extension
  has a layout for it: `.supplementalActivityFamilies([.small])`
  ([Apple](https://developer.apple.com/documentation/activitykit/creating-custom-views-for-live-activities)).
- ⚠️ A watch app can't start a Live Activity. It can ask the iPhone app to do it, with a
  [message](../README.md#phone-messaging-health-and-push-notifications).
- ⚠️ Nobody has tried the tap with Watchious yet: it takes a real iPhone and watch.

## Wear OS: Tiles of your own and ongoing activities in C#

A `[Service]` in `Platforms/WearOS` gets into the manifest by its attributes, as in every .NET for Android app. Android starts
the app's process for it, without a screen, and `WatchiousProcess.App.Services` has the services that `WatchiousProgram.cs`
registers ([the app's lifetime](../README.md#the-apps-lifetime)).

The examples need a picture `Platforms/WearOS/Resources/drawable/steps.xml`, and the Tile Microsoft's binding in the app's project:

```xml
<ItemGroup Condition="$([MSBuild]::GetTargetPlatformIdentifier('$(TargetFramework)')) == 'android'">
  <PackageReference Include="Xamarin.AndroidX.Wear.Tiles" Version="1.6.2" />
</ItemGroup>
```

### A Tile of your own on Wear OS

`Platforms/WearOS/StepsTile.cs`, with the same `Steps` as [the complication](#complications). A tap opens the page `/week`. A page
writes `StepsTile.Update()` between `#if ANDROID` and `#endif` after a change.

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
- To see it, run the app with the name of its class:

  ```bash
  dotnet build -t:Run -f net10.0-android -p:WatchiousShowTile=StepsTile
  ```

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

## A widget of your own on an Apple Watch

A [complication in C#](#complications) looks as Watchious draws it. For another look, or for something that it can't do, write the
widget yourself. [WidgetKit](https://developer.apple.com/documentation/widgetkit) draws the same one as a complication on the watch
face and as a card in the Smart Stack. It wants a widget extension, a small program of its own inside the app, written in Swift.
Put its files into a folder and name the folder in the app's project. The build compiles it, gives it the app's version, signs it,
and puts it into the app and its App Store package. The two Swift files and the C# class below show the steps of
[the complication](#complications):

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
  several entries when you know what comes, and it needs none. A server can also reload it with [WidgetKit's own
  push](https://developer.apple.com/documentation/widgetkit/updating-widgets-with-widgetkit-push-notifications). That brings no
  data, so the widget's Swift has to download it.

### Signing and trying the widget

- ⚠️ **The extension has an App ID and a provisioning profile of its own.** Its identifier is the watch app's with the folder's
  name after it, such as `com.example.myapp.watchkitapp.Widgets`. On developer.apple.com, register the App Group, and add it to
  both App IDs. The build finds the profile on the Mac as it does the app's
  ([signing](../README.md#signing-for-an-apple-watch)). `WatchiousExtensionProvision` names one instead, and with
  `WatchiousAutomaticProvisioning=true` Xcode makes it.
- **A button in a widget, and a widget that the user configures,** need an [App Intent](https://developer.apple.com/documentation/appintents) in
  the Swift. The build makes the metadata that the watch reads of it.
- The preview and [live mode](../README.md#preview-inspector-and-live-mode) don't show it. In the simulator, press the crown and
  turn it to see the Smart Stack.

What else the item can say: [the SDK's README](../src/Watchious.Sdk/README.md#widget-extensions-on-watchos). Without Swift,
[a card](#cards) in one of Watchious's own layouts goes into the Smart Stack too.

## Where the two watches differ

- ⚠️ **A notification at a time comes up to an hour late on Wear OS**, unless the project sets
  [`WatchiousExactAlarms`](../README.md#watch-apis). An Apple Watch is on time.
- **After a restart of the watch**, scheduled notifications still come on both. On Wear OS, one whose time came while the watch
  was off comes once it is on again.
- **With the wrist down**, both watches keep showing the app on a dimmed screen, and end that on their own terms ([the always-on
  screen](../README.md#the-always-on-screen)). Only a session, a workout or the [location in the
  background](../README.md#location) keeps the app running.
- **Background tasks** run when the watch likes. watchOS allows a few seconds, and few runs an hour. Android allows about ten
  minutes. A repeating task runs every 15 minutes at the most.
- **A push** has actions on an Apple Watch. On Wear OS the app shows it itself to have them ([push
  notifications](../README.md#push-notifications)).
- **A session** ends by itself on an Apple Watch, after 10 minutes to an hour. On Wear OS it runs until the app stops it.
