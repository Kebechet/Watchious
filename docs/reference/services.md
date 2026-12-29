---
title: Services
---

# Services

An app gets them from dependency injection, in a page with `@inject`.

## Watch APIs

{services}

## Pages, health, the phone and push

| Service | watchOS | Wear OS |
|---|---|---|
| `INavigation` | `NavigationStack`, and sheets for modal pages | `BasicSwipeToDismissBox` for each page, and the back button |
| `IDialogService` | `alert`, `confirmationDialog` and sheets | `AlertDialog`, `ConfirmationDialog` and the system's text input |
| `ITheme` | the colors of the controls | Material's `ColorScheme`, with the watch face's own colors when the app wants them |
| `IPageState` | `UserDefaults` | the activity's saved state |
| `ICanvas` | SwiftUI's `Canvas` | Compose's `DrawScope` |
| `IHealthService`, `IHealthWorkoutService` | HealthKit: `HKWorkoutSession` with `HKLiveWorkoutBuilder`, and the records in Health | Health Services' `ExerciseClient` in a foreground service |
| `IAppleWorkoutService` | HealthKit: the activities, the heart rate zones and the effort of an `HKWorkout` | ⚠️ throws `FeatureNotSupportedException` |
| `IAppleWorkoutPlanService` | WorkoutKit: `WorkoutPlan` and `WorkoutScheduler` | ⚠️ throws `FeatureNotSupportedException` |
| `IHeartRateService` | HealthKit, each heart rate that the watch records | Health Services, live |
| `IDailyTotalsService` | HealthKit, the sums of the day | Health Services, the daily data types |
| `IPhoneMessaging`, `IPhoneFileTransfer` | WatchConnectivity | the Wearable Data Layer |
| `IActivityRecognition` | Core Motion: `CMMotionActivityManager` | Google Play services' Activity Recognition |
| `IAudioManager`, `IAudioPlayer`, `IAudioRecorder`, `IAudioSource` | `AVAudioPlayer` and `AVAudioRecorder` | `MediaPlayer` and `MediaRecorder` |
| `IInAppBilling` | StoreKit 2 | Google Play's Billing Library |
| `IAppleSignInAuthenticator` | AuthenticationServices: `ASAuthorizationAppleIDProvider` | ⚠️ throws `FeatureNotSupportedException` |
| `ICredentialManager` | ⚠️ throws `FeatureNotSupportedException` | Android's Credential Manager |
| `IPrivateCloudCompute` | Foundation Models, with Apple's model on Private Cloud Compute | ❌ `Status` is `NotSupported` |
| `IMediaPlayer` | `AVQueuePlayer` and the Now Playing framework | Media3: `ExoPlayer` in a `MediaSessionService` |
| `IBluetooth`, `IBluetoothDevice` | Core Bluetooth | `BluetoothLeScanner` and `BluetoothGatt` |
| `IGeocoding`, `IMap` | MapKit, and Apple Maps | Android's `Geocoder`, and the map app that the user has |
| `IPushNotifications` | Apple Push Notification service | Firebase Cloud Messaging |
| `IComplications` | WidgetKit | Wear OS's complication data sources |
| `IGlanceCards` | WidgetKit | Wear OS's Tiles |
| `IControlToggles` | WidgetKit's controls | ❌ nobody shows them |
| `IWatchFace` | ❌ `NotSupported`: Apple allows no faces of apps | Watch Face Push, from Wear OS 6 on |
| `IActionButton` | App Intents: the next press of an Apple Watch Ultra's Action button | ❌ no such button |

## What the app writes itself

Watchious calls these, some of them while no page is open or in an app that the watch started only for that.

- `IWatchiousErrorHandler`: every exception that the app didn't catch.
- `ILaunchRouteHandler`: which page a tapped notification or a link opens.
- `INotificationHandler`: a tapped notification, its buttons and its answers.
- `IBackgroundTask`: what `IBackgroundTasks` runs.
- `IBackgroundTransferHandler`: a finished download or upload.
- `IRuntimeSessionHandler`: a smart alarm that starts.
- `IWorkoutHandler`: each finished workout.
- `IHeartRateHandler`: the heart rates of the day.
- `IPhoneMessageHandler`: a message from the phone.
- `IPhoneFileHandler`: a file from the phone.
- `IPushHandler`: a push from the app's server.
- `IComplicationProvider`: what a complication shows.
- `IGlanceCardProvider`: what a Tile, or a card in the Smart Stack, shows.
- `IControlToggle`: what a switch in the Control Center of an Apple Watch turns on and off.
- `IAppIntent`: what Siri and the Shortcuts app of an Apple Watch run.
- `IDrawable`: the picture of a `GraphicsView`, which it draws on the `ICanvas` it gets.
- `IPage`: a base class for pages, when an app doesn't want `PageBase`.
