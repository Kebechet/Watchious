# A Garmin watch

A Garmin watch can't run C#: an app for it is written in Monkey C, for Garmin's own virtual machine
(https://github.com/Kebechet/Watchious/issues/1). So a Watchious app runs in **the phone's app**, and a small Connect IQ app on the
watch shows its pages as native menus and tells the phone which row the user selected.

⚠️ **This is another kind of app than on Wear OS and an Apple Watch:**

- It works only near the phone, while the phone's app runs.
- **Android phones only.** The watch reaches the phone's app through Garmin Connect, which allows a request to the phone's own address without
  HTTPS on Android. iOS also stops an app soon after the user has left it.
- A page is a list of rows. Layouts, colors, images, charts, maps and animations don't show ([what does](#what-a-page-shows)).
- There are no watch APIs: no heart rate, no haptics, no workouts. A page that injects one of them fails.
- ⚠️ **Not tried on a real watch yet**, nor in Garmin's simulator.

- [The phone's app](#the-phones-app)
- [The watch's app](#the-watchs-app)
- [What a page shows](#what-a-page-shows)
- [When it doesn't connect](#when-it-doesnt-connect)

## The phone's app

It can be a MAUI app or a .NET for Android app. Put the Watchious pages into a class library that both the phone's app and the watch apps
for Wear OS and watchOS reference: `Button` or `Label` is a control of MAUI and of Watchious, and the library keeps them apart.

```xml
<!-- The library with the pages -->
<Project Sdk="Microsoft.NET.Sdk.Razor">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Kebechet.Watchious.Controls" Version="..." />
  </ItemGroup>
</Project>
```

The phone's app references the library and `Kebechet.Watchious.Garmin`, and runs a `GarminServer`.

⚠️ **It needs a foreground service.** Android stops an app about ten seconds after the user has left it, and the watch then gets no answer
any more. A foreground service keeps it running, with a notification that the user sees:

```csharp
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Watchious.Garmin;
using Watchious.Hosting;

[assembly: UsesPermission(Android.Manifest.Permission.Internet)]
[assembly: UsesPermission(Android.Manifest.Permission.ForegroundService)]
[assembly: UsesPermission(Android.Manifest.Permission.ForegroundServiceConnectedDevice)]
// Android starts a service of that type only for an app with a permission like this one.
[assembly: UsesPermission(Android.Manifest.Permission.ChangeNetworkState)]

[Service(Exported = false, ForegroundServiceType = ForegroundService.TypeConnectedDevice)]
public class GarminService : Service
{
    private const string Channel = "garmin";

    private GarminServer? _server;

    public static event Action<GarminPairingRequestedEventArgs>? PairingRequested;

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        if (_server is not null)
        {
            return StartCommandResult.Sticky;
        }

        var notifications = (NotificationManager)GetSystemService(NotificationService)!;
        notifications.CreateNotificationChannel(new NotificationChannel(Channel, "Garmin watch", NotificationImportance.Low));
        var notification = new Notification.Builder(this, Channel)
            .SetContentTitle("Ready for your Garmin watch")
            .SetSmallIcon(Android.Resource.Drawable.StatNotifySync)
            .Build();
        if (OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            StartForeground(1, notification, ForegroundService.TypeConnectedDevice);
        }
        else
        {
            StartForeground(1, notification);
        }

        _server = new GarminServer(CreateApp, new GarminServerOptions
        {
            PairedWatchesPath = Path.Combine(FilesDir!.AbsolutePath, "garmin-watches"),
        });
        _server.PairingRequested += OnPairingRequested;
        _server.Start();
        return StartCommandResult.Sticky;
    }

    public override void OnDestroy()
    {
        if (_server is not null)
        {
            _server.PairingRequested -= OnPairingRequested;
            _ = _server.DisposeAsync().AsTask();
        }

        base.OnDestroy();
    }

    private void OnPairingRequested(object? sender, GarminPairingRequestedEventArgs args)
    {
        PairingRequested?.Invoke(args);
    }

    // The app of the pages, as in WatchiousProgram.cs of the watch's project.
    private static WatchiousApp CreateApp()
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.UseWatchiousApp<HomePage>();
        return builder.Build();
    }
}
```

Start it from the phone's app, for example in its `MainActivity`: `StartForegroundService(new Intent(this, typeof(GarminService)))`. It runs until
the app stops it with `StopService`.
⚠️ Google Play asks what a foreground service is for when you release the app: this one talks to a connected watch.

**A new watch has to be allowed.** Any app on the phone can ask the server, so it shows the pages only to a watch that the user has
allowed. The watch shows a code of six digits, and `PairingRequested` brings the same code to the phone's app. In its `MainActivity`:

```csharp
protected override void OnCreate(Bundle? savedInstanceState)
{
    base.OnCreate(savedInstanceState);
    GarminService.PairingRequested += OnPairingRequested;
    StartForegroundService(new Intent(this, typeof(GarminService)));
}

protected override void OnDestroy()
{
    GarminService.PairingRequested -= OnPairingRequested;
    base.OnDestroy();
}

private void OnPairingRequested(GarminPairingRequestedEventArgs args)
{
    RunOnUiThread(() => new AlertDialog.Builder(this)
        .SetTitle("New Garmin watch")!
        .SetMessage($"Allow the watch that shows {args.Code}?")!
        .SetPositiveButton("Allow", (_, _) => args.Accept())!
        .SetNegativeButton("Don't allow", (_, _) => { })!
        .Show());
}
```

- Each watch has an app of its own on the phone. It is closed when the watch hasn't asked for a minute (`SessionTimeout`), and the
  user then starts at the first page again. What should stay belongs into a file or a database of the phone's app.
- What the pages inject, such as a service of your own, the app registers in `CreateApp`, or `GarminServerOptions.ConfigureServices` does.

## The watch's app

It is in Watchious's repository, [`platforms/Garmin`](https://github.com/Kebechet/Watchious/tree/main/platforms/Garmin), as Monkey C that
your app takes over:

1. Install Garmin's [Connect IQ SDK](https://developer.garmin.com/connect-iq/sdk/) and its extension for Visual Studio Code. The SDK
   Manager also downloads the watches you want to support.
2. Copy the folder into your repository, from the tag of the version of `Kebechet.Watchious.Garmin` that the phone's app uses. An update of
   the package brings a new version of the folder.
3. In `manifest.xml`, put an id of your own in place of the zeros, 32 hex digits such as `[guid]::NewGuid().ToString('N')` gives in
   PowerShell. ⚠️ It stays the app's id for good. Name the watches you support there too.
4. In `resources`, change the app's name, its icon and its texts. For another language, add a folder such as `resources-deu` with
   the same texts, and the language to `manifest.xml`.
5. Run it from Visual Studio Code, and release it in Garmin's
   [Connect IQ store](https://developer.garmin.com/connect-iq/submit-an-app/), apart from the phone's app.

With another `Port` in `GarminServerOptions`, change it in `source/Phone.mc` too.

## What a page shows

The page becomes a menu with its `Title`, in the order of its controls. All of it works with the buttons of a watch without a touchscreen.

| Control | On the watch |
|---|---|
| `Label` | A row. Selecting it shows the whole text, as a menu cuts off a long one |
| `Button`, `IconButton`, `ToolbarItem`, `NavigationLink`, a `Card` with `OnClick` | A row that the user selects |
| `Toggle`, `CheckBox`, `RadioButton` | A row with a switch |
| `Picker` | A row with the value, which opens a menu of the items |
| `Stepper`, `Slider`, `DigitalCrownRotation` | The value, and the rows "+" and "−" |
| `Gauge`, `ProgressView`, `LabeledContent` | A row with the value |
| `HStack`, `GridRow` or `Card` with only texts in it | One row: the first text, and the others below it |
| `TextField`, `Editor`, `DatePicker`, `TimePicker`, `DurationPicker` | A row with the value, which the user can't change there |
| `VStack`, `ScrollView`, `List`, `Section`, `TabView` and other containers | The rows of what is in them |
| `Image`, `Chart`, `GraphicsView`, the shapes, maps, a view of your own | Its `Description` as a row, and nothing without one |
| A `Label` with a running time or a date, the buttons beside a swiped row | Nothing |

Navigation, dialogs and the page of an error work as on the other watches. The back button closes the page, and on the first page
the app.

## When it doesn't connect

| The watch says | What to do |
|---|---|
| "Open the app on your phone", with a number | The phone's app doesn't run or isn't in reach. The numbers are those of Garmin's [`Communications`](https://developer.garmin.com/connect-iq/api-docs/Toybox/Communications.html): -104 means that the watch isn't connected to the phone, and -1001 that Garmin Connect wants HTTPS, which an older version of it did for the phone's own address too: update it |
| "This page is too long for the watch" | The watch has no room for so many rows. Show fewer of them, or put a part of them on a page of their own |

In Garmin's simulator, turn off the setting that devices require HTTPS. The server can run on the computer then, for example in a console app that
references the same library.
