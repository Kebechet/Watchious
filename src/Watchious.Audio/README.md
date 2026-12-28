# Kebechet.Watchious.Audio

Plays sounds and records with the microphone in a [Watchious](https://github.com/Kebechet/Watchious) app. Watchious is a .NET MAUI
alternative for Wear OS and watchOS, using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders
it as native SwiftUI on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

`IAudioManager`, in the shape of [Plugin.Maui.Audio](https://github.com/jfversluis/Plugin.Maui.Audio): players for the app's sounds and
its recordings, and a recorder. It uses `AVAudioPlayer` and `AVAudioRecorder` on watchOS, `MediaPlayer` and `MediaRecorder` on Wear OS.

## When an app needs it

For a timer's beep or a voice memo. A haptic needs no package (`IHaptics`), and neither do spoken words (`ITextToSpeech`). The SDK
doesn't add this package: the app references it at the SDK's version, `$(WatchiousVersion)`, and registers it. Only an app that records
says why it needs the microphone:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.Audio" Version="$(WatchiousVersion)" />
  <WatchiousUsageDescription Include="Microphone" Text="Records your voice memos." />
</ItemGroup>
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off and give `Kebechet.Watchious.Audio` a
`PackageVersion` there at the SDK's version, written out (a library project has no `$(WatchiousVersion)`). Nothing reports it left at an
older version, so an update of the SDK changes it too.

```csharp
using Watchious.Audio;

builder.Services.AddAudio();
```

Then a page or service injects `IAudioManager`. A sound from the app's `Resources/Raw` folder:

```csharp
await using var file = await FileSystem.OpenAppPackageFileAsync("beep.wav");
beep = Audio.CreatePlayer(file);
beep.Play();
```

## More

"Sounds and recording" in the [Watchious README](https://github.com/Kebechet/Watchious#sounds-and-recording).
