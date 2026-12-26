# Setting up an Apple Watch app

From a new Mac to the template's app in the watchOS simulator, and then on your own Apple Watch. Each step ends with a ✅: what
you see when it worked. The menus are those of Xcode 27.2 and watchOS 27, in December 2026.

- [The Mac](#the-mac)
- [From Windows or Linux](#from-windows-or-linux)
- [A real Apple Watch](#a-real-apple-watch)

You can look at an app without any of this: its [preview](../README.md#try-it) runs in the browser on every computer.

## The Mac

An Apple Watch app is built on a Mac, whatever computer you write it on. Xcode 27.2 runs on Macs with Apple silicon and [macOS
26.6 or newer](https://developer.apple.com/support/xcode/).

### 1. Xcode

Install it from the App Store, or an exact version from [Apple's downloads](https://developer.apple.com/download/all/?q=Xcode).
[Supported versions](../README.md#supported-versions) names the one that Watchious is tested with. Then, in Terminal:

```bash
sudo xcode-select -s /Applications/Xcode.app
sudo xcodebuild -license          # Apple's license, to read and accept
sudo xcodebuild -runFirstLaunch
```

✅ `xcodebuild -version` prints Xcode's version.

### 2. The watchOS simulator

```bash
xcodebuild -downloadPlatform watchOS
```

The simulator takes about 4 GB of the disk, and Xcode another 4 GB.

✅ `xcrun simctl list runtimes` has a line that begins with `watchOS 27`.

### 3. .NET

Install the [.NET SDK](https://dotnet.microsoft.com/download), and then the workloads that belong to it:

```bash
sudo dotnet workload install ios --version 10.0.404
```

`10.0.404` is the workload set for the .NET SDK `10.0.404`; [Supported versions](../README.md#supported-versions) has the tested
ones. An app that is for Wear OS too needs `ios android`. Leave out `sudo` when .NET is in your own folder, where
`dotnet-install.sh` puts it.

✅ `dotnet workload list` has `ios` in it.

### 4. The app

```bash
dotnet new install Kebechet.Watchious.Templates
dotnet new watchious -n MyWatchApp --platforms watchos
cd MyWatchApp
dotnet msbuild -t:WatchiousDoctor -tl:off
```

✅ The doctor ends with `Everything is there.` Otherwise it names what is missing and the command or page to get it
([WATCHIOUS025](troubleshooting.md#watchious025)).

### 5. The simulator

```bash
dotnet run -f net10.0-watchos
```

✅ The simulator shows "Hello" with a count, and its button counts up. Ctrl+C in Terminal ends the app. When the build stops
instead, look its code up in [Troubleshooting](troubleshooting.md); an app that starts and then fails says why in [its
log](troubleshooting.md#where-the-logs-are).

## From Windows or Linux

The Mac builds the app over ssh and starts it in its simulator or on the watch. It needs steps 1 to 3 from above.

### 1. Let the Mac take a login

On the Mac: System Settings > General > Sharing > Remote Login.

✅ The info button beside it shows the command to log in with, such as `ssh me@my-mac.local`.

### 2. Log in with a key

A build can't enter your password. On your computer, make a key if you have none:

```bash
ssh-keygen -t ed25519
```

Then put its public half on the Mac. On Linux:

```bash
ssh-copy-id me@my-mac.local
```

In PowerShell on Windows:

```powershell
Get-Content ~\.ssh\id_ed25519.pub | ssh me@my-mac.local "umask 077; mkdir -p .ssh; tr -d '\r' >> .ssh/authorized_keys"
```

✅ `ssh me@my-mac.local` logs in without the Mac's password. ⚠️ Do it once by hand: ssh asks whether you know the Mac, which a
build can't answer. A key with a passphrase has to be in the ssh agent (`ssh-add`).

### 3. The app

In the app's folder on your computer:

```bash
dotnet msbuild -t:WatchiousDoctor -tl:off -p:WatchiousRemoteMac=me@my-mac.local
dotnet run -f net10.0-watchos -p:WatchiousRemoteMac=me@my-mac.local
```

✅ The doctor has a part for the Mac and ends with `Everything is there.` The app then opens in the simulator on the Mac's
screen, and its log comes to your terminal.

With an environment variable `WatchiousRemoteMac` you don't have to type it each time. ⚠️ In Git Bash, a path on the Mac needs
`MSYS_NO_PATHCONV=1`, as [Troubleshooting](troubleshooting.md#a-path-on-the-mac-becomes-a-windows-path) explains.

## A real Apple Watch

It needs watchOS 27. Keep it on its charger or your wrist, near the Mac, with Bluetooth on and in the same Wi-Fi.

### 1. Your Apple account

In Xcode's Settings > Apple Accounts, sign in. Then choose your team, click Manage Certificates, and with the add button (+)
make an "Apple Development" certificate, unless the list has one of this Mac.

A membership in the [Apple Developer Program](https://developer.apple.com/programs/) isn't needed [to try an app on your own
watch](https://developer.apple.com/support/compare-memberships/), but without one the app stops working after 7 days, until you
build and install it again, and [push
notifications](https://developer.apple.com/help/account/reference/supported-capabilities-watchos), TestFlight and the App Store
are left out. ⚠️ Watchious itself hasn't been tried without one yet.

✅ On the Mac, `security find-identity -v -p codesigning` lists an "Apple Development" certificate.

### 2. Pair the watch with the Mac

Open Xcode > Open Developer Tool > Device Hub. Click the add button (+) in the toolbar, choose Pair Nearby Device…, then the
Apple Watch, and [follow the
instructions](https://developer.apple.com/documentation/xcode/managing-your-simulated-and-physical-devices-in-device-hub). Tap
Trust on the watch. The iPhone doesn't have to be there. ⚠️ After an update of watchOS, pair again.

✅ The watch is in Device Hub's sidebar, and `xcrun devicectl list devices` has it with its UDID.

### 3. Developer Mode

On the watch: Settings > Privacy & Security > Developer Mode. Turn it on and tap Restart. After the restart tap Turn On, and
enter the watch's passcode. The entry is there [only once a pairing has
begun](https://developer.apple.com/documentation/xcode/enabling-developer-mode-on-a-device).

✅ The switch is still on after the restart.

### 4. Install the app

```bash
dotnet run -f net10.0-watchos --list-devices                                                        # the watch's UDID
dotnet run -f net10.0-watchos -r ios-arm64 --device <UDID> -p:WatchiousAutomaticProvisioning=true
```

A watch takes only an app that was signed for it. `WatchiousAutomaticProvisioning=true` lets Xcode make what is missing for
that. ⚠️ It changes your Apple developer account: it adds an App ID for the app, registers the watch and makes a provisioning
profile. Later runs find the profile on the Mac and don't need the property. [Signing for an Apple
Watch](../README.md#signing-for-an-apple-watch) says how the build chooses.

⚠️ Do this first install at the Mac: macOS asks whether `codesign` may use your certificate's key. Enter the Mac's password and
click Always Allow, or it asks again for every build.

✅ The app is among the watch's apps, and your terminal shows its log. Open it on the watch: watchOS doesn't bring an app that
was started from the Mac to the front.

- [WATCHIOUS020](troubleshooting.md#watchious020): nothing on the Mac can sign the app, and the message says why.
- [WATCHIOUS024](troubleshooting.md#watchious024): the watch wasn't reached. Most often it sleeps.

### 5. The same from Windows or Linux

Add `-p:WatchiousRemoteMac=me@my-mac.local` to both commands. ⚠️ The Mac's keychain, which holds the certificate's key, is
locked for a login over ssh. A script on the Mac has to unlock it, such as `~/unlock.sh`:

```bash
#!/bin/bash
security unlock-keychain -p "$(cat ~/.keychain-password)" ~/Library/Keychains/login.keychain-db
```

`~/.keychain-password` has the password of your Mac in it. Keep it from others with `chmod 600 ~/.keychain-password`, make the
script runnable with `chmod 700 ~/unlock.sh`, and name it in the build:

```bash
dotnet run -f net10.0-watchos -r ios-arm64 --device <UDID> \
  -p:WatchiousRemoteMac=me@my-mac.local "-p:WatchiousRemoteBeforeBuild=~/unlock.sh"
```

✅ The same as in step 4.

### By hand

In a company, often only an administrator may change the developer account. In [Certificates, Identifiers &
Profiles](https://developer.apple.com/account/resources) the app needs:

1. **A certificate** of the type "Apple Development", for [a signing
   request](https://developer.apple.com/help/account/certificates/create-a-certificate-signing-request) made on the Mac that
   builds.
2. **The watch,** [registered](https://developer.apple.com/help/account/devices/register-a-single-device) with the UDID that
   `--list-devices` shows.
3. **An App ID** [for the bundle ID](https://developer.apple.com/help/account/identifiers/register-an-app-id)
   `<ApplicationId>.watchkitapp`, such as `com.companyname.mywatchapp.watchkitapp`, with the capabilities that the app uses,
   such as HealthKit.
4. **A provisioning profile** [of the type "iOS App
   Development"](https://developer.apple.com/help/account/provisioning-profiles/create-a-development-provisioning-profile),
   which is for watchOS too, with the three from above. Download it on the Mac and open it, so that Xcode installs it.

✅ `dotnet run` without `WatchiousAutomaticProvisioning` says which certificate and profile it took, and installs the app.

## Next

- [Running, logs and quick changes](../README.md#running-logs-and-quick-changes), and [live
  mode](../README.md#preview-inspector-and-live-mode), which shows a change on the watch without installing the app again.
- [Shipping to the App Store](shipping.md#app-store).
