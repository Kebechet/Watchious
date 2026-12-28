# Kebechet.Watchious.Media

Plays music and podcasts with the screen off in a [Watchious](https://github.com/Kebechet/Watchious) app. Watchious is a .NET MAUI
alternative for Wear OS and watchOS, using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders
it as native SwiftUI on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

`IMediaPlayer`, the app's one player for songs and episodes, with a queue. It goes on with the screen off and behind other apps, and the
watch's media controls and the buttons of headphones turn it too. It uses `AVQueuePlayer` and the Now Playing framework on watchOS, and
Media3 (`ExoPlayer` in a `MediaSessionService`) on Wear OS.

## When an app needs it

For music, podcasts or a radio station. For a beep or a voice memo there is `Kebechet.Watchious.Audio`, and for spoken words
`ITextToSpeech`. The SDK doesn't add this package: the app references it at the SDK's version, `$(WatchiousVersion)`, and registers it.
The package brings the background mode and the permissions itself:

```xml
<PackageReference Include="Kebechet.Watchious.Media" Version="$(WatchiousVersion)" />
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off and give `Kebechet.Watchious.Media` a
`PackageVersion` there at the SDK's version, written out (a library project has no `$(WatchiousVersion)`). Nothing reports it left at an
older version, so an update of the SDK changes it too.

```csharp
using Watchious.Media;

builder.Services.AddMediaPlayer();
```

Then a page or service injects `IMediaPlayer`:

```csharp
Media.SetQueue([
    new MediaItem(MediaSource.FromUri("https://example.com/12.mp3")) { Title = "The long run", Artist = "Run talk" },
    new MediaItem(MediaSource.FromUri("https://example.com/13.mp3")) { Title = "Shoes", Artist = "Run talk" },
]);
Media.SkipInterval = TimeSpan.FromSeconds(30);
Media.Play();
```

⚠️ Call `Play` while the app is on the screen: without headphones the watch then asks for them.

## More

"Music and podcasts" in the [Watchious README](https://github.com/Kebechet/Watchious#music-and-podcasts).
