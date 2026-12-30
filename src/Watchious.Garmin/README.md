# Kebechet.Watchious.Garmin

Shows a [Watchious](https://github.com/Kebechet/Watchious) app on a Garmin watch, from the phone. Watchious is a .NET MAUI
alternative for Wear OS and watchOS, using the Blazor rendering engine. A watch app is written once in C# and Razor, and on those
watches it runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next, and this package hasn't been tried on a real watch yet.

## What it is

A Garmin watch can't run C#. So the app runs in the phone's app, and a small Connect IQ app on the watch shows its pages as native menus:
`GarminServer` answers that app through Garmin Connect on the phone.

⚠️ It works only near an Android phone whose app runs, and a page is a list of rows: no layouts, no images, no watch APIs.

## When an app needs it

Only for Garmin watches, in the phone's app (.NET MAUI or .NET for Android). The pages come from a class library that references
`Kebechet.Watchious.Controls` at the same version, and that the apps for Wear OS and watchOS can use too.

```csharp
using Watchious.Garmin;

var server = new GarminServer(CreateApp, new GarminServerOptions
{
    PairedWatchesPath = Path.Combine(FileSystem.AppDataDirectory, "garmin-watches"),
});
server.PairingRequested += OnPairingRequested; // shows args.Code to the user, and calls args.Accept()
server.Start();
```

⚠️ Run it in a foreground service: Android stops an app soon after the user has left it.

## More

[A Garmin watch](https://github.com/Kebechet/Watchious/blob/main/docs/setup-garmin.md): the service, the watch's app and what a page shows.
