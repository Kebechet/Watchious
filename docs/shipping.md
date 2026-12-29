# Shipping to the stores

From a finished app to Google Play and the App Store: what to build, what each store asks for, which of its questions
Watchious's packages bring with them, and how to read a crash report afterwards. The stores change their rules; each one here
links to its page, and was read in December 2026.

- [Google Play](#google-play)
- [App Store](#app-store)
- [From CI](#from-ci)
- [Reading a crash report](#reading-a-crash-report)

Before that: try the app on a real watch ([Apple Watch](setup-watchos.md#a-real-apple-watch), [Wear OS](setup-wearos.md#a-real-watch)), and go through
the [Wear OS quality checklist](wear-os-quality.md), which Google's reviewers use.

## Google Play

### The bundle

```bash
dotnet publish -f net10.0-android -c Release \
  -p:AndroidKeyStore=true -p:AndroidSigningKeyStore=upload.keystore -p:AndroidSigningKeyAlias=upload \
  -p:AndroidSigningKeyPass=env:UPLOAD_KEY_PASSWORD -p:AndroidSigningStorePass=env:UPLOAD_KEY_PASSWORD
```

`bin/Release/net10.0-android/publish/<ApplicationId>-Signed.aab` is what you upload. `env:` reads the password from an
environment variable, so that it isn't in the command or its log. A keystore comes from the JDK, once:
`keytool -genkeypair -keystore upload.keystore -alias upload -keyalg RSA -keysize 4096 -validity 10000`.

⚠️ Without these properties the build signs with a debug key, and Play refuses the bundle.

⚠️ Keep the keystore. With Play App Signing, Google holds the key that signs the app for the watches and yours only signs the
upload, so [a lost one can be replaced](https://support.google.com/googleplay/android-developer/answer/9842756).

### Version numbers

`ApplicationDisplayVersion` is what people see, and `ApplicationVersion` is Android's `versionCode`, a whole number that every
upload has to raise.

**With a phone app:** Google asks for
[the same package name and signing key](https://developer.android.com/docs/quality-guidelines/wear-app-quality) for the phone and
the watch app (WO-G7), and the phone messages need the same. One Play listing then holds both, and
[no two of its uploads can have the same `versionCode`](https://developer.android.com/training/wearables/packaging). Give the watch
app a range of its own. Google's example puts the target API level first, then the version, then a number for the watch build:

```xml
<ApplicationVersion>12</ApplicationVersion>
<!-- 36 (API level), 012 (version 1.2), 00 (release), 01 (watch build) -->
<ApplicationVersion Condition="$([MSBuild]::GetTargetPlatformIdentifier('$(TargetFramework)')) == 'android'">360120001</ApplicationVersion>
```

### In the Play Console

1. **Add the form factor:** Test and release > Advanced settings > Form factors > Add form factor > Wear OS. Releases for watches
   go to [tracks of their own](https://support.google.com/googleplay/android-developer/answer/13295490).
2. **Closed testing first.** An app for watches has to go through
   [a closed test](https://developer.android.com/training/wearables/packaging#test-track). ⚠️ A personal developer account made after
   13 November 2023 needs [at least 12 testers for 14 days in a row](https://support.google.com/googleplay/android-developer/answer/14151465)
   before Play lets it publish.
3. **Opt in to Wear OS** and its review policy, in the same Advanced settings.
4. **The listing** has to say "Wear OS", and needs
   [at least one square screenshot from the watch](https://support.google.com/googleplay/android-developer/answer/9866151), 384x384
   pixels or more, with nothing around the app: no frame, no added text, no transparency.
   [`dotnet build -t:WatchiousScreenshots -f net10.0-android`](../src/Watchious.Sdk/README.md#pictures-for-the-stores) makes them, in each
   language of the listing, on the emulator or a watch.

The template's manifest already says what Play looks for: the feature `android.hardware.type.watch`, and
`com.google.android.wearable.standalone`, which is `true` for an app that works without a phone.

### What the packages declare, and what Play asks about it

Play reads the permissions of the uploaded bundle and asks about some of them under **App content**. These come from Watchious, so
you may not know that your app has them:

| Comes from | Permissions | What to fill in |
| --- | --- | --- |
| Every Wear OS app | `INTERNET`, `ACCESS_NETWORK_STATE`, `CHANGE_NETWORK_STATE`, `VIBRATE`, `POST_NOTIFICATIONS`, `RECEIVE_BOOT_COMPLETED` | nothing |
| Kebechet.Watchious.Health | `BODY_SENSORS` (up to Android 15), `health.READ_HEART_RATE`, `ACTIVITY_RECOGNITION` | the [health permissions declaration](https://support.google.com/googleplay/android-developer/answer/12991134): one reason per permission. It asks for a privacy policy too |
| Kebechet.Watchious.Health | `FOREGROUND_SERVICE_HEALTH`, for the running workout | the [foreground service declaration](https://support.google.com/googleplay/android-developer/answer/13392821) for the type `health`, with a video of a user who starts a workout |
| `WatchiousHealthInBackground` | `BODY_SENSORS_BACKGROUND`, `health.READ_HEALTH_DATA_IN_BACKGROUND` | the health declaration, with the reason why the app needs the data while it is closed |
| Workout routes (`WatchiousWorkoutRoutes`) | `ACCESS_FINE_LOCATION`, `ACCESS_COARSE_LOCATION`, `FOREGROUND_SERVICE_LOCATION` | the foreground service declaration for the type `location` |
| `WatchiousRuntimeSession` | `FOREGROUND_SERVICE_*` of the session's type, `WAKE_LOCK` | the foreground service declaration for that type |
| `WatchiousBackgroundLocation` | `FOREGROUND_SERVICE_LOCATION` | the foreground service declaration for the type `location` |
| `WatchiousBackgroundRecording` | `FOREGROUND_SERVICE_MICROPHONE` | the foreground service declaration for the type `microphone` |
| Your [`WatchiousWatchFace`](system-integration.md#a-watch-face-for-wear-os) | `com.google.wear.permission.PUSH_WATCH_FACES`, `com.google.wear.permission.SET_PUSHED_WATCH_FACE_AS_ACTIVE` | nothing that we know of. ⚠️ Nobody has published such an app made with Watchious yet |
| Kebechet.Watchious.InAppBilling | `com.android.vending.BILLING` | nothing here. The products are made under **Monetize with Play**, once a bundle with this permission is on a track. What works in the app [has to be sold through Google Play](https://support.google.com/googleplay/android-developer/answer/9858738) |
| Kebechet.Watchious.Media | `FOREGROUND_SERVICE_MEDIA_PLAYBACK`, `WAKE_LOCK` | the foreground service declaration for the type `mediaPlayback`, with a video of a user who plays something |
| `WatchiousExactAlarms` = `Use`, and a `SmartAlarm` session | `USE_EXACT_ALARM` | only [alarm clock and calendar apps](https://developer.android.com/about/versions/14/changes/schedule-exact-alarms) should have it. `Schedule` needs no form, but the user has to allow it |
| Your `WatchiousUsageDescription Location` | `ACCESS_FINE_LOCATION`, `ACCESS_COARSE_LOCATION` | nothing, while the app uses the location only when it is open |
| Your `WatchiousUsageDescription LocationAlways` | `ACCESS_BACKGROUND_LOCATION` | the [location permissions declaration](https://support.google.com/googleplay/android-developer/answer/9799150), with a video of the feature that needs it. Google refuses an app that could do with the location while it is open |

Every app fills in these two as well, whatever its packages:

- **[Health apps](https://support.google.com/googleplay/android-developer/answer/14738291).** An app without health features says so
  there.
- **[Data safety](https://support.google.com/googleplay/android-developer/answer/10787469).** It asks what leaves the watch. Watchious
  itself sends nothing to anyone: the health data, the location and the settings stay on the watch until your code sends them.
  Kebechet.Watchious.Push brings Firebase Cloud Messaging, and
  [Firebase lists what that collects](https://firebase.google.com/docs/android/play-data-disclosure). With
  Kebechet.Watchious.InAppBilling, Google Play has the user's purchases; your app collects them when it sends them to your server.

`aapt2 dump permissions <the .apk next to the bundle>` lists what your app ended up with (`aapt2` is in the Android SDK's
`build-tools`).

### Target API level

Play accepts an update only when it [targets a recent Android version](https://support.google.com/googleplay/android-developer/answer/11926878):
since 31 August 2026 API level 35 or higher for Wear OS. `net10.0-android` targets 36 and `net11.0-android` 37, so an update of the
.NET SDK takes care of it. The bundle has 64-bit code, which
[Wear OS apps need since 15 September 2026](https://developer.android.com/docs/quality-guidelines/wear-app-quality), next to the 32-bit
code that watches like the Galaxy Watch run.

## App Store

### What to set up once

1. **Two App IDs** on [developer.apple.com](https://developer.apple.com/account/resources/identifiers/list): the app's `ApplicationId`, and the
   same with `.watchkitapp`, which is the watch app. Apple delivers a watch app inside an iPhone app, and the build makes an empty one
   for it, which no user ever sees. The capabilities (HealthKit, Push Notifications) belong to the `.watchkitapp` one, and are those
   of your project's `WatchiousEntitlement` items.
2. **Two App Store profiles**, one for each App ID, and an Apple Distribution certificate. The build finds them on the Mac, or takes the
   ones you name with `CodesignProvision` (the watch app) and `WatchiousContainerProvision` (the empty iPhone app).
   ⚠️ An app with [complications](system-integration.md#complications), [cards](system-integration.md#cards) or
   [controls](system-integration.md#controls-in-the-control-center) needs a third App ID and a third profile for the extension that the build
   makes, `<ApplicationId>.watchkitapp.Glance`, which `WatchiousGlanceProvision` names. An app with [a widget
   extension of its own](system-integration.md#a-widget-of-your-own-on-an-apple-watch) needs another App ID and profile for that one, which
   `WatchiousExtensionProvision` names.
3. **The app's record** in App Store Connect: a new app for the platform **iOS**, because
   [a watch-only app counts as iOS there](https://developer.apple.com/help/app-store-connect/create-an-app-record/add-a-new-app/), with the
   `ApplicationId` as its bundle ID.

A watch app that ships inside your own iPhone app needs none of the empty app's parts: see [With an iPhone app](#with-an-iphone-app).

### The package

```bash
dotnet build -f net10.0-watchos -c Release -r ios-arm64 -p:BuildIpa=true
```

`bin/Release/net10.0-watchos/ios-arm64/<project>.ipa` is what you upload, with Apple's
[Transporter app or `altool`](https://developer.apple.com/help/app-store-connect/manage-builds/upload-builds/), or [from CI](#from-ci). Raise `ApplicationVersion` for each
upload. The build then appears under TestFlight, where [100 people of your team](https://developer.apple.com/help/app-store-connect/test-a-beta-version/testflight-overview/)
can install it at once, and up to 10,000 others after a review of the first build.

⚠️ A build made in Windows needs the Mac's keychain unlocked, see
[signing](../README.md#signing-for-an-apple-watch).

### With an iPhone app

The watch app goes to the App Store inside the iPhone app, in one package and with one record. How the iPhone project takes in the
watch project is under "Companion apps" in the [README](../README.md#project-and-packaging). For a release:

1. **The same two App IDs and App Store profiles**, but the first one is now your iPhone app's: it needs the capabilities of the iPhone app,
   and the `.watchkitapp` one those of the watch app. Both profiles need the same certificate.
2. **One version.** App Store Connect refuses a package whose two apps have different versions. The build therefore gives the watch app the
   iPhone project's `ApplicationDisplayVersion` and `ApplicationVersion`, whatever the watch project says. ⚠️ Only a version in the watch
   project's own `Info.plist` wins, and stops the build ([`WATCHIOUS036`](troubleshooting.md#watchious036)).
3. **The package**, on a Mac, from the iPhone project:

   ```bash
   dotnet publish MyPhone.csproj -f net10.0-ios -c Release -r ios-arm64 -p:ArchiveOnBuild=true \
     "-p:CodesignKey=Apple Distribution: <your name> (<team id>)" "-p:CodesignProvision=<the iPhone app's profile>"
   ```

   This is [the command of any MAUI app](https://learn.microsoft.com/dotnet/maui/ios/deployment/publish-cli). The build signs the watch app with
   the same certificate, and with the installed App Store profile of its bundle identifier. The `CodesignProvision` of the
   `WatchiousWatchApp` item names another one.
4. **The upload** is the `.ipa` in `bin/Release/net10.0-ios/ios-arm64/publish`, as [above](#the-package). It has the
   [symbols](#apple-watch) of both apps.

CI builds this package from the phone sample every week, signs it with a certificate made for the run, and checks both apps in it.
⚠️ App Store Connect itself hasn't seen such a package yet, only the one of a watch-only app.

### What App Store Connect and the reviewers ask

| Question | Where the answer comes from |
| --- | --- |
| Purpose strings: why does the app want the location, the motion data, the health data? (`ITMS-90683` when one is missing) | your `WatchiousUsageDescription` items. The reviewer reads them, and [wants to know what the data is for](https://developer.apple.com/app-store/review/guidelines/#data-collection-and-storage) |
| The privacy manifest: which of Apple's APIs that need a reason does the app use? (`ITMS-91053`) | the build writes it for .NET and for Watchious, and adds your own `Platforms/watchOS/PrivacyInfo.xcprivacy` to it |
| Encryption | the build answers "only what is exempt" (`ITSAppUsesNonExemptEncryption`), which is right for HTTPS. Set the key in your `Info.plist` when the app has encryption of its own |
| App Privacy: what does the app collect? | you, in App Store Connect. Watchious itself collects nothing |
| Background modes | a workout (`workout-processing`) and the [runtime session](../README.md#watch-apis) you chose. ⚠️ Apple accepts a mode [only for what it is meant for](https://developer.apple.com/app-store/review/guidelines/#software-requirements). Say in the review notes where the reviewer finds the feature |
| HealthKit | the data [must not be used for advertising](https://developer.apple.com/app-store/review/guidelines/#health-and-health-research), and nothing made up may be written to it. The app's description should mention the Health app |
| Purchases | the Paid Applications Agreement, signed by the account holder, and the products. ⚠️ The first product of each type [goes to the review together with a new version of the app](https://developer.apple.com/help/app-store-connect/manage-submissions-to-app-review/submit-an-in-app-purchase/). The reviewer looks for [a button that restores purchases, and for what a subscription gives and costs](https://developer.apple.com/app-store/review/guidelines/#in-app-purchase) before the user buys it |
| A login | a demo account in the review notes |
| Screenshots | one size for the whole listing, [any of Apple's](https://developer.apple.com/help/app-store-connect/reference/app-information/screenshot-specifications/): 422x514 (Ultra 3 and 4), 416x496 (Series 10 to 12), 368x448 (SE), for example. [`dotnet build -t:WatchiousScreenshots -f net10.0-watchos`](../src/Watchious.Sdk/README.md#pictures-for-the-stores) makes them in the simulator, in each language of the listing |

## From CI

Two GitHub Actions workflows build the app, sign it with secrets and upload it. Copy the file for each store into your repository's
`.github/workflows`, change the values under `env` (the project, the .NET and Xcode versions, the last version you uploaded), and add
the secrets that its first lines list:

| Workflow | Uploads to | Runs on |
| --- | --- | --- |
| [`ship-wear-os.yml`](../.github/workflows/ship-wear-os.yml) | Google Play's internal testing, or another track of yours | Linux |
| [`ship-apple-watch.yml`](../.github/workflows/ship-apple-watch.yml) | TestFlight | macOS |

They run when you start them (Actions > Ship to … > Run workflow), and "Only build and sign" tries everything but the upload. Each
run raises the version number by itself. Watchious runs both every week on a demo app with keys made for the run.

⚠️ Whoever can change a workflow in the repository can read its secrets. In a team, put them into an
[environment](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments) that only your main branch
may use, and name it in the job (`environment: stores`).

### Google Play's secrets

⚠️ Upload the first bundle by hand in the Play Console:
[the API only changes an app that has one](https://developers.google.com/android-publisher/edits). Take the bundle that the workflow keeps
with the run, and add the Wear OS form factor before ([In the Play Console](#in-the-play-console)).

1. **`UPLOAD_KEYSTORE`** and **`UPLOAD_KEYSTORE_PASSWORD`:** the keystore of [the bundle](#the-bundle) as text, and its password.
2. **`PLAY_SERVICE_ACCOUNT`:** in the Google Cloud Console, enable the
   [Google Play Developer API](https://developers.google.com/android-publisher/getting_started) for a project, make a service account and a JSON
   key for it. The secret is the content of that file. Then invite the account's e-mail address in the Play Console (Users and
   permissions) with the permission "Release apps to testing tracks" for this app, which can't publish to production.

The tracks for watches have [names of their own](https://developers.google.com/android-publisher/tracks#ff-track-name): `wear:qa` is internal
testing, `wear:beta` open testing, and `wear:<name>` a closed test with that name. Until the app was published once, Play takes only
drafts ("Only releases with status draft may be created on draft app"): choose "Upload as a draft" and release it in the Play Console.

### TestFlight's secrets

⚠️ The app's record has to be in App Store Connect before ([What to set up once](#what-to-set-up-once)).

1. **`DISTRIBUTION_CERTIFICATE`** and **`DISTRIBUTION_CERTIFICATE_PASSWORD`:** in Keychain Access on the Mac, export the Apple Distribution
   certificate together with its private key as a `.p12` file, with a password. The secrets are the file as text, and the password.
2. **`WATCH_APP_PROFILE`** and **`IPHONE_STUB_PROFILE`:** the two App Store profiles as text, from
   [developer.apple.com](https://developer.apple.com/account/resources/profiles/list). ⚠️ They are for one certificate: a new certificate needs new
   profiles. An app with complications, cards or controls also has **`GLANCE_PROFILE`**, and one with a widget extension of its own **`WIDGET_PROFILE`**:
   the profile of that extension.
3. **`APP_STORE_CONNECT_KEY`**, **`APP_STORE_CONNECT_KEY_ID`** and **`APP_STORE_CONNECT_ISSUER_ID`:** a
   [team key](https://developer.apple.com/documentation/appstoreconnectapi/creating-api-keys-for-app-store-connect-api) with the role Developer
   (App Store Connect > Users and Access > Integrations). ⚠️ Apple lets you download its file only once.

A file as text, for a secret:

```bash
base64 -i certificate.p12 | pbcopy      # macOS
base64 -w0 upload.keystore              # Linux
```

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("$PWD\upload.keystore")) | Set-Clipboard
```

### Another CI system

The steps are the same everywhere, and the two workflows have them as commands that run in any shell:

1. **Wear OS**, on any computer: the .NET SDK, `dotnet workload install android`, a JDK (17 to 21) and the Android SDK. Write the keystore
   from its secret to a file, then build [the bundle](#the-bundle) with `-p:ApplicationVersion=<a higher number>`.
2. **Upload it** with four requests to the
   [Google Play Developer API](https://developers.google.com/android-publisher/edits): open an edit, upload the bundle, put its version code on the
   track, commit the edit. `gcloud` makes the access token from the service account's key. Until the commit nothing has changed in Play.
3. **Apple Watch**, on a Mac with Xcode: the .NET SDK and `dotnet workload install ios android`. Import the `.p12` into a keychain made for
   the run, and allow `codesign` to use it (`security set-key-partition-list`), or the build waits for someone to enter a password.
   Then build [the package](#the-package) with `CodesignKey` (the certificate's SHA-1), `CodesignProvision`, `WatchiousContainerProvision`,
   `WatchiousGlanceProvision` and `WatchiousExtensionProvision` if the app has those extensions, and `ApplicationVersion`.
4. **Upload it** with `xcrun altool --upload-package <file>.ipa --api-key <id> --api-issuer <id> --p8-file-path <file>.p8`. App Store Connect
   takes a while to process it, and sends an e-mail when something is wrong with it.

## Reading a crash report

An exception in a page or an event handler doesn't end the app: the watch shows [an error page](../README.md#errors), and
`IWatchiousErrorHandler` gives it to your crash reporting service. What is left for the stores' own reports is a crash of the app's
process, such as by an exception on a thread that the app started. The handler gets that one as well, right before the process ends:
⚠️ it has to save the report, or send it, before it returns.

### Apple Watch

A crash report from an Apple Watch has addresses instead of names. The symbols that turn them into names are of one exact build:

- **In the `.ipa`.** App Store Connect uses them for the crashes of TestFlight and App Store users, and Xcode shows those with names
  (Window > Organizer > Crashes). `IpaIncludeSymbols=false` leaves them out.
- **In `<app>.app.dSYM`**, next to the app in `bin/Release/net10.0-watchos/ios-arm64`, for a report that you have as a file. ⚠️ The next
  build overwrites it: keep it with each version you ship. A `BuildIpa` build from Windows brings it back from the Mac. An iPhone app with
  a watch app inside has it next to itself, as `<app>.watch.app.dSYM`.

To name the addresses of a report (`.ips`) on a Mac, with
[the script that comes with Xcode](https://developer.apple.com/documentation/xcode/adding-identifiable-symbol-names-to-a-crash-report):

```bash
cd /Applications/Xcode.app/Contents/SharedFrameworks/CoreSymbolicationDT.framework/Resources
python3 CrashSymbolicator.py ~/crash/MyWatch.ips -d ~/crash/MyWatch.app.dSYM -o ~/crash/MyWatch-named.ips
```

Methods of C# have their namespace, class and name joined with `_`, and Swift's have their usual names. This is a click on a button
that ended the app, from the top:

```text
S_P_CoreLib_System_RuntimeExceptionHelpers__FailFast                      RuntimeExceptionHelpers.cs:338
Microsoft_AspNetCore_Components_..._EventCallbackWorkItem__InvokeAsync_0
Watchious_Hosts_watchOS_Watchious_Hosts_watchOS_WatchOSBridge__Dispatch   WatchOSBridge.cs:87
WatchiousStore.dispatch(_:_:value:)                                       WatchiousStore.swift:66
NodeView.dispatch(_:value:)                                               NodeView.swift:105
```

⚠️ A method you expect can be missing, as the button's own handler is here: the compiler merges short methods into their callers, and
a method whose last step is a call is gone from the list by then.

The `UUID` of the report's app has to be the one that `xcrun dwarfdump --uuid <app>.app.dSYM` prints. Another one means that the
`.dSYM` is of another build.

### Wear OS

- **C#:** the names are in the app itself, so the watch's log has them (without line numbers) and needs no file:
  `adb logcat -s Watchious AndroidRuntime mono-rt DOTNET`. Android's crash entry has them too, with the C# exception:
  `adb shell dumpsys dropbox --print data_app_crash`.
- **Java and Kotlin:** a Release build runs R8, which removes unused code and merges methods. It writes how to undo that to `mapping.txt`, in
  `bin/Release/net10.0-android` and next to the bundle in `publish`. The `.aab` has a copy that Play uses
  [without another upload](https://support.google.com/googleplay/android-developer/answer/9848633). Only an `.apk` needs the file uploaded by hand.
- **Native code:** .NET for Android puts no debug symbols of its runtime libraries into the bundle, so a crash inside .NET itself has
  few names.
