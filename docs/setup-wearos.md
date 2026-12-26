# Setting up a Wear OS app

From a new computer to the template's app in the Wear OS emulator, and then on your own watch, on Windows, macOS or Linux. Each
step ends with a ✅: what you see when it worked.

- [The computer](#the-computer)
- [A real watch](#a-real-watch)

You can look at an app without most of this: its [preview](../README.md#try-it) runs in the browser, and needs only the first
step.

## The computer

### 1. .NET

Install the [.NET SDK](https://dotnet.microsoft.com/download), and then its workload for Android:

```bash
dotnet workload install android
```

On macOS and Linux put `sudo` in front, unless .NET is in your own folder, where `dotnet-install.sh` puts it.

✅ `dotnet workload list` has `android` in it.

### 2. A JDK

Install [Microsoft's build of OpenJDK](https://learn.microsoft.com/java/openjdk/download), version 21, which suits .NET 10 and
11. ⚠️ The one inside Android Studio doesn't count: .NET doesn't look for it there. A JDK in another place is named by the
environment variable `JAVA_HOME`.

✅ `java -version` in a new terminal prints `21`.

### 3. The Android SDK

Install [Android Studio](https://developer.android.com/studio) and start it once: its wizard installs the Android SDK and the
emulator. Then open its SDK Manager and tick, under SDK Platforms, the API level that the app targets: 36 with .NET 10, 37.0
with .NET 11.

✅ The SDK Manager says "Installed" beside it.

### 4. The app

```bash
dotnet new install Kebechet.Watchious.Templates
dotnet new watchious -n MyWatchApp --platforms wearos
cd MyWatchApp
dotnet msbuild -t:WatchiousDoctor -tl:off
```

✅ The doctor ends with `Everything is there.` Otherwise it names what is missing and the command or page to get it
([WATCHIOUS025](troubleshooting.md#watchious025)).

### 5. An emulator

In Android Studio, open the Device Manager: under More Actions on the welcome screen, or in the Tools menu of a project. Click
Create (+), and [choose Wear OS and a watch](https://developer.android.com/training/wearables/get-started/creating), such as
"Wear OS Large Round". Start it.

✅ `adb devices` lists it, such as `emulator-5554   device`. `adb` is in the folder `platform-tools` of the Android SDK, whose
place the doctor prints.

### 6. The app in the emulator

```bash
dotnet run -f net10.0-android
```

✅ The emulator shows "Hello" with a count, and its button counts up. When the build stops instead, look its code up in
[Troubleshooting](troubleshooting.md); an app that starts and then fails says why in [its
log](troubleshooting.md#where-the-logs-are).

## A real watch

It needs Wear OS 3 or newer, and is [reached over
Wi-Fi](https://developer.android.com/training/wearables/get-started/debug-wifi). The watch and the computer have to be in the
same network, and it has to let them talk to each other. Many company networks don't; a phone's hotspot does.

### 1. Developer options

They are hidden until you tap one entry of the watch's settings several times:

| Watch | Where | Taps |
|---|---|---|
| Google Pixel Watch, and most others | Settings > System > About > Versions > [Build number](https://developer.android.com/studio/debug/dev-options) | 7 |
| Samsung Galaxy Watch | Settings > About watch > Software information > [Software version](https://developer.samsung.com/health/sensor/guide/connect-watch.html) | 5 |

✅ The watch's Settings end with a new entry, "Developer options".

### 2. Wireless debugging

In Developer options turn on ADB debugging, then Wireless debugging, and allow it for this network. On a Galaxy Watch also turn
on "Turn off automatic Wi-Fi", which keeps the watch in the Wi-Fi.

✅ The page Wireless debugging shows an IP address and a port, such as `192.168.1.20:41237`.

### 3. Pair, once

On the watch: Developer options > Wireless debugging > Pair new device. It shows a code, and the address with **another port**.
With that address, on the computer:

```bash
adb pair 192.168.1.20:37099
```

✅ adb asks for the code, and then says `Successfully paired to 192.168.1.20:37099`.

### 4. Connect

With the address from step 2:

```bash
adb connect 192.168.1.20:41237
```

✅ `adb devices` lists `192.168.1.20:41237   device`. ⚠️ Connect again, with the port that the watch then shows, after wireless
debugging was off or the network changed. Pairing stays.

- `unauthorized`: the watch asks whether to trust the computer. Tap "Always allow from this computer".
- `offline`, or no line: turn Wireless debugging off and on again, and connect with the new port. On its charger the watch stays
  awake with "Stay awake when charging" in Developer options.
- `adb pair` or `adb connect` doesn't get an answer: the network keeps the two apart, or a VPN or firewall on the computer does.

### 5. The app on the watch

```bash
dotnet run -f net10.0-android --device 192.168.1.20:41237
```

✅ The app opens on the watch, and your terminal shows its log. Without `--device`, `dotnet run` asks which one to take when
there are several.

## Next

- [Running, logs and quick changes](../README.md#running-logs-and-quick-changes), and [live
  mode](../README.md#preview-inspector-and-live-mode), which shows a change on the watch without installing the app again.
- [The Wear OS quality checklist](wear-os-quality.md), and [shipping to Google Play](shipping.md#google-play).
