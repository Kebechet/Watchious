# Kebechet.Watchious.Health

Health for [Watchious](https://github.com/Kebechet/Watchious), a .NET MAUI alternative for Wear OS and watchOS,
using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as native SwiftUI
on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

What a watch app does with health data: permissions and live workouts with heart rate, with HealthKit on watchOS and
Health Services on Wear OS. It has [Kebechet.Maui.Health](https://github.com/Kebechet/Maui.Health)'s service names
(`IHealthService`, `Activity.Start/Pause/Resume/End`) and its types, from the MAUI-free `Kebechet.Types.Health`
(`WorkoutDto`, `HeartRateDto`, `ActivityType`, `WorkoutSession`...), so a watch workout reaches a phone app that uses
Maui.Health as the same type. A workout keeps running when the user leaves the app.

## When an app needs it

When the watch app uses health data. The SDK doesn't add it: the app references it at the SDK's version,
`$(WatchiousVersion)`, and registers it:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.Health" Version="$(WatchiousVersion)" />
</ItemGroup>
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off and give
`Kebechet.Watchious.Health` a `PackageVersion` there at the SDK's version, written out (a library project has no
`$(WatchiousVersion)`). Nothing reports it left at an older version, so an update of the SDK changes it too.

```csharp
using Watchious.Health;

builder.Services.AddWatchiousHealth();
```

Then a page or service injects `IHealthService`.

- watchOS: the app declares the HealthKit entitlement and says what it does with the data. The build fails without them
  (`WATCHIOUS012`):
  ```xml
  <ItemGroup>
    <WatchiousEntitlement Include="HealthKit" />
    <WatchiousUsageDescription Include="HealthRead" Text="Shows your heart rate during a workout." />
    <WatchiousUsageDescription Include="HealthWrite" Text="Saves your workouts." />
  </ItemGroup>
  ```
  The SDK compiles the package's Swift (`HealthKitWorkout.swift`) into the app's SwiftUI host.
- watchOS: the package adds the background modes `workout-processing`, without which a workout stops in the background, and
  `audio`, which sounds and haptics during a workout need. ⚠️ App Store review asks what each mode is for: an app without
  sounds and haptics during a workout sets `<WatchiousWorkoutAudio>false</WatchiousWorkoutAudio>` in its project.
- Wear OS: the package's Android library declares the permissions it needs, and asks for them itself.

## When a workout ends

⚠️ Not only when the app calls `Activity.End()`. Another app may start a workout, and a watch runs one at a time; the user may
take a permission away; the watch may end one that is paused for too long, or fail. So save workouts in a handler, which gets
each finished one, also when no page is open:

```csharp
builder.Services.AddWorkoutHandler<WorkoutLog>();

public sealed class WorkoutLog(IWorkoutStorage storage) : IWorkoutHandler
{
    public Task OnWorkoutEndedAsync(WorkoutEndedEventArgs ended, CancellationToken cancellationToken)
    {
        return storage.SaveAsync(ended.Workout, isComplete: ended.Reason == WorkoutEndReason.User);
    }
}
```

`Workout` has the times, pauses and heart rate that the app measured until then. `Reason` is `User` (through `End`), `OtherApp`,
`PermissionLost`, `System`, `Failed`, or `AppStopped`: the app was killed and the workout didn't outlive it, so it comes at the
app's next start, as it was at most 30 seconds before. When a handler throws, the same workout comes again at the next start.

A page that shows the workout listens to `Activity.WorkoutEnded` and `Activity.StateChanged`, and unsubscribes in `Dispose`.
`StateChanged` follows the watch, which can pause a workout too: on an Apple Watch the user pauses and resumes it by pressing
both buttons.

Starting a workout ends another app's. On Wear OS `Start` throws a `WorkoutStartException` with
`WorkoutStartError.OtherAppsWorkoutRunning` instead, so that the app can ask first:

```csharp
try
{
    await Health.Activity.Start(ActivityType.Running);
}
catch (WorkoutStartException exception) when (exception.Error == WorkoutStartError.OtherAppsWorkoutRunning)
{
    // Ask the user, then:
    // await Health.Activity.Start(ActivityType.Running, options: new WorkoutOptions { ReplaceOtherAppsWorkout = true });
}
```

⚠️ watchOS doesn't tell an app whether another one's workout runs, so there `Start` ends it without this error.

## Permissions

`RequestPermissions` takes `HealthDataType.HeartRate` and `ExerciseSession`. Any other type throws
`HealthDataTypeNotSupportedException`, in the desktop preview too.

## License

Watchious is MIT-licensed. This package also contains, unchanged, Google's Health Services client library and its
protos (Apache-2.0) and the protobuf runtime it repackages (BSD-3-Clause): `THIRD-PARTY-NOTICES.txt` in the package
lists them, with their licenses.

## More

"Phone messaging, health and push notifications" in the
[Watchious README](https://github.com/Kebechet/Watchious#phone-messaging-health-and-push-notifications).
