# Kebechet.Watchious.Health

Health for [Watchious](https://github.com/Kebechet/Watchious), a .NET MAUI alternative for Wear OS and watchOS,
using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as native SwiftUI
on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

What a watch app does with health data: permissions, live workouts with heart rate, calories, distance, pace, route, laps and goals, the
heart rate without a workout, and today's steps, distance, floors and energy, with HealthKit on watchOS and Health Services on Wear OS.
On an Apple Watch also several sports in one workout, heart rate zones, plans for its Workout app, and what it keeps in Health: the
steps of the last days, sleep, the rings, mindful sessions and more.
It has [Kebechet.Maui.Health](https://github.com/Kebechet/Maui.Health)'s service names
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
- An app that records routes sets a property more ("The route"), as does one that gets the heart rate while it is closed ("Through the
  day").

## Which workouts

A watch has a kind of workout for most of `ActivityType`, but not for each, and Wear OS watches differ. So ask it:

```csharp
var capabilities = await Health.Activity.GetCapabilities();
var canPlayTennis = capabilities.IsSupported(ActivityType.Tennis);
var measuresHeartRate = capabilities.GetMetrics(ActivityType.Tennis).Contains(WorkoutMetric.HeartRate);
```

`Start` throws a `WorkoutStartException` for a type that the watch doesn't have (`WorkoutStartError.ActivityTypeNotSupported`)
and without the user's permission for workouts (`MissingPermission`). `ActivityType.Unknown` is a workout of no particular kind,
for everything else.

A swim needs to know where, and in a pool its length, by which the watch counts the laps:

```csharp
await Health.Activity.Start(ActivityType.Swimming, options: new WorkoutOptions { Swim = Swim.Pool(25) });
await Health.Activity.Start(ActivityType.Swimming, options: new WorkoutOptions { Swim = Swim.OpenWater });
```

A run or a ride counts as one outdoors, unless the app says otherwise. It matters: a treadmill has no GPS, and Wear OS has a
type of its own for a treadmill, a stationary bike, a rowing machine and a stair machine:

```csharp
await Health.Activity.Start(ActivityType.Running, options: new WorkoutOptions { Place = WorkoutPlace.Indoor });
```

On Wear OS a workout runs without the heart rate when the user allowed workouts but not the heart rate.

## What a workout measures

While a workout runs, `Activity.MetricsReceived` brings everything it has measured so far, about every second or few, and
`Activity.GetMetrics()` the same for a page that opens during it. The finished `WorkoutDto` has the totals.

| `WorkoutMetrics` | `WorkoutDto` | |
|---|---|---|
| `HeartRate` | `AverageHeartRate`, `MaxHeartRate`, `MinHeartRate` | beats per minute; each single one also comes as a `HeartRateSample` with `Activity.HeartRateReceived` |
| `EnergyBurned` | `EnergyBurned` | kilocalories since the start |
| `Distance` | `Distance` | meters since the start |
| `Speed`, `PacePerKilometer` | | the current speed in meters per second, and as the time for a kilometer |

```csharp
protected override void OnInitialized()
{
    Health.Activity.MetricsReceived += OnMetrics;
}

public void Dispose()
{
    Health.Activity.MetricsReceived -= OnMetrics;
}

private void OnMetrics(object? sender, WorkoutMetrics received)
{
    _ = InvokeAsync(() =>
    {
        metrics = received;
        StateHasChanged();
    });
}
```

A value is null until the watch gives it, and stays null when the watch doesn't measure it (`GetCapabilities`) or the user
hasn't allowed it. Asking for `HealthDataType.ExerciseSession` asks for all of them.

HealthKit has nine kinds of distance (walking and running, cycling, swimming, rowing...), and a user of an Apple Watch is asked
for each. ⚠️ So tell which workouts the app offers, and it asks only for what those measure:

```csharp
builder.Services.AddWatchiousHealth(options => options.ActivityTypes = [ActivityType.Running, ActivityType.Cycling]);
```

The distance is the watch's own estimate, from the steps for a run or a walk. The speed is the watch's too where it measures one
(Health Services does for most kinds), and otherwise comes from the distance of the last 20 seconds.

⚠️ The two watches count calories differently: an Apple Watch gives the active energy, and Wear OS's Health Services include the
basal rate, which the user burns without any activity too. So don't compare them with each other.

## Laps, goals and the automatic pause

`Activity.MarkLap()` ends a lap and begins the next one, for a round, an interval or a set. It returns what the user did in it:

```csharp
var lap = await Health.Activity.MarkLap();
text = $"Lap {lap.Number}: {lap.ActiveDuration:m\\:ss}, {lap.Distance:F0} m, {lap.AverageHeartRate:F0} bpm";
```

- `Activity.LapEnded` brings each to a page that shows them, and `Activity.GetLaps()` those so far, for a page that opens during
  the workout.
- `WorkoutEndedEventArgs.Laps` has them all, and as the last one the rest of the workout. It is empty when the app marked none.
- A pause doesn't count in `ActiveDuration`, and a lap can be marked during one.
- An Apple Watch keeps each lap in Health as a segment of the workout. HealthKit's own laps are for rounds of the same length,
  such as those of a pool, which the watch counts itself.

A goal tells the app when the user has reached something, once or again and again:

```csharp
var kilometer = WorkoutGoal.Distance(1000, isRepeated: true);
var options = new WorkoutOptions { Goals = [kilometer, WorkoutGoal.Time(TimeSpan.FromMinutes(30))] };

Health.Activity.GoalReached += OnGoalReached;
await Health.Activity.Start(ActivityType.Running, options: options);
```

`WorkoutGoal` has a `Distance`, an `EnergyBurned` and a `Time`, in which pauses don't count. The event's `Count` says how often
the user has reached a repeated goal. An app makes intervals by marking a lap at each one. The workout goes on after a goal:
ending it is up to the app.

⚠️ While the screen is off, a Wear OS watch holds back what it measures, for up to a few minutes. A goal still comes at once, if the
watch's Health Services know that goal for the activity type. Another one comes with the next values.

With `PauseAutomatically` the watch pauses the workout while the user stands still, and `Activity.StateChanged` tells both:

```csharp
var capabilities = await Health.Activity.GetCapabilities();
var options = new WorkoutOptions { PauseAutomatically = capabilities.CanPauseAutomatically(ActivityType.Running) };
```

⚠️ Only Wear OS has it for an app, and only for some activity types. For any other, and always on an Apple Watch, `Start` throws
a `WorkoutStartException` with `WorkoutStartError.AutomaticPauseNotSupported`. On an Apple Watch the user can turn it on for
runs in the watch's settings.

## Several sports and heart rate zones on an Apple Watch

Three things about a workout exist only on an Apple Watch: several sports in one, the heart rate zones, and how hard it was.
`IAppleWorkoutService` has them, and `IsSupported` tells whether the app runs on one:

```razor
@inject IHealthService Health
@inject IAppleWorkoutService AppleWorkouts

@code {
    private async Task StartAsync()
    {
        await Health.Activity.Start(ActivityType.SwimBikeRun);
        await AppleWorkouts.BeginActivity(ActivityType.Swimming, Swim.OpenWater);
    }

    private async Task LeaveTheWaterAsync()
    {
        await AppleWorkouts.BeginActivity(ActivityType.Transition);
    }
}
```

- `Activity.Start` with `ActivityType.SwimBikeRun` starts a triathlon, or any other mix of swimming, cycling and running.
  `BeginActivity` begins the next sport and ends the one before. `ActivityType.Transition` is the time between two.
- `WorkoutMetrics` and the `WorkoutDto` are for the whole workout: the distance is that of all sports.
- `GetDetails()` has each sport so far, with its time, distance, energy and heart rates, and `GetDetails(id)` those of a workout
  that has ended, by the `Id` of its `WorkoutDto`.

The same details have the time in each heart rate zone. Health works the zones out for its user, or the user sets them in the Health
settings:

```csharp
var details = await AppleWorkouts.GetDetails();
foreach (var zone in details?.HeartRateZones ?? [])
{
    Console.WriteLine($"Zone {zone.Number}, from {zone.Minimum:F0} bpm: {zone.Duration:m\\:ss}");
}
```

`HeartRateZoneChanged` tells when the heart rate comes into another zone, for a color or a haptic. `GetHeartRateZones()` has the
user's zones without a workout.

After a workout an app may ask how hard it was, from 1 to 10. Health keeps it as the workout's effort:

```csharp
await Health.WriteHealthData(new WorkoutEffortWriteData { WorkoutId = workout.Id, Score = 7 });
```

⚠️ On Wear OS `BeginActivity`, both `GetDetails`, `GetHeartRateZones` and saving an effort throw `FeatureNotSupportedException`. A
triathlon there is three workouts.

## Plans for the Apple Watch's Workout app

An app that plans training doesn't have to record it: an Apple Watch's own Workout app takes the plan and runs it, with its metrics,
alerts and route.

```csharp
var plan = new CustomWorkoutPlan
{
    ActivityType = ActivityType.Running,
    Place = WorkoutPlace.Outdoor,
    Name = "6 × 400 m",
    WarmUp = new() { Goal = WorkoutGoal.Time(TimeSpan.FromMinutes(10)) },
    Blocks =
    [
        new()
        {
            Repeat = 6,
            Steps =
            [
                new() { Goal = WorkoutGoal.Distance(400), Alert = WorkoutAlert.HeartRateZone(4) },
                new() { Goal = WorkoutGoal.Time(TimeSpan.FromSeconds(90)), IsRecovery = true },
            ],
        },
    ],
    CoolDown = new(),
};
```

A step without a goal lasts until the user ends it. `SingleGoalWorkoutPlan`, `PacerWorkoutPlan` and `SwimBikeRunWorkoutPlan` are the other
kinds. `IAppleWorkoutPlanService` takes each of them, now or for a day:

```razor
@inject IAppleWorkoutPlanService Plans

@code {
    private async Task StartNowAsync()
    {
        await Plans.OpenInWorkoutApp(plan);
    }

    private async Task PlanAsync()
    {
        await Plans.Schedule(plan, DateTime.Today.AddDays(1).AddHours(7));
    }
}
```

- `OpenInWorkoutApp` leaves the app: the Workout app comes with the plan, and the user starts it there.
- `Schedule` asks the user the first time, and throws a `PermissionException` when they refuse. The plan then waits in the Workout app
  under the app's name.
- `GetScheduled` has the app's plans, and tells with `IsComplete` which are done. `Remove` and `MarkComplete` take one of them. The watch
  keeps only `MaximumScheduled`, so an app removes the old ones.
- The Workout app doesn't take every goal and alert for every activity. For one that it doesn't take, both calls throw a
  `NotSupportedException` that names the goal or the alert. The watch also drops some plans without saying why, such as a custom plan
  without blocks: `Schedule` looks for the plan afterwards, and throws an `InvalidOperationException` when it isn't there.

What the watchOS 27 simulator took, of the activities tried:

| | Running, cycling | Stationary bike | Swimming, walking, hiking, rowing | Strength, yoga, HIIT |
| --- | --- | --- | --- | --- |
| Goals of a custom plan's step | distance, time | distance, time | distance, time | time |
| Goals of a `SingleGoalWorkoutPlan` | distance, time, energy | time, energy | distance, time, energy | time, energy |
| Alerts | all, but no power zone for running | all | heart rate and its zone | heart rate and its zone |
| `PacerWorkoutPlan` | yes | no | no | no |

⚠️ Only an Apple Watch has it. On Wear OS and in the preview `IsSupported` is false, and the calls throw `FeatureNotSupportedException`.

## The route

A workout with `RecordRoute` also records where the user goes, with the watch's GPS. The app's project says so, and why:

```xml
<PropertyGroup>
  <WatchiousWorkoutRoutes>true</WatchiousWorkoutRoutes>
</PropertyGroup>
<ItemGroup>
  <WatchiousUsageDescription Include="Location" Text="Records your way during a workout." />
</ItemGroup>
```

⚠️ Only an app that records routes should set it: it adds the background mode `location` on watchOS and the foreground service type
`location` with its permissions on Wear OS, and App Store review and Google Play ask what an app needs each for.

```csharp
var isAllowed = await Health.Activity.RequestRoutePermission();
await Health.Activity.Start(ActivityType.Running, options: new WorkoutOptions { RecordRoute = isAllowed });
```

`RequestRoutePermission` asks for the precise location (`Permissions.LocationWhenInUse`), and on an Apple Watch also whether the app may save routes in Health. A
workout with `RecordRoute` starts only when it can have a route. Otherwise `Start` throws a `WorkoutStartException`, and the app
can start one without:

| `WorkoutStartError` | |
|---|---|
| `MissingLocationPermission` | the user hasn't allowed the precise location |
| `LocationTurnedOff` | location is off in the watch's settings, for all apps |
| `RouteNotSupported` | the watch has no positions for this activity type: `GetMetrics` of its `WorkoutCapabilities` has no `WorkoutMetric.Route` |

During the workout `Activity.LocationReceived` brings each position, about one a second, and `Activity.GetRoute()` all of them so
far, for a page that opens during it. The finished route is `WorkoutEndedEventArgs.Route`, in a handler and in
`Activity.WorkoutEnded` ("When a workout ends"). A position is a `Location` of Watchious.Essentials, with its time, altitude,
speed and accuracy. The route has none from the pauses, and none that is off by more than 50 meters. It is kept on the watch while
the workout runs, so it survives a restart of the app, and is deleted once the app has it. On an Apple Watch the workout in Health
has it too.

The GPS needs a while and an open sky for its first position, and it takes much of the battery. With the route on, a Wear OS
watch takes the distance and the speed from the GPS too.

## When the app dies during a workout

A crash or a watch that needs the memory doesn't end the workout. The watch starts the app again by itself, without its screen, and
`IHealthService` picks the workout up: `Activity.GetActive()` has it with its title and pauses, and the totals go on. Only the
heart rate summary and the route can miss up to 30 seconds from before.

- watchOS gives the running session back to the app.
- On Wear OS the workout's foreground service has a process of its own (`:workout`, about 13 MB, only during a workout). It keeps the
  permissions, without which Health Services ends a workout within a second, and has Android start the app again. Health Services
  holds what it measures until then.
- ⚠️ An app with an `Application` class of its own in C# (`[Application]`) has the service in the app's process, since Android
  creates that class in each process and .NET runs only in the app's. There Health Services usually ends the workout with the app.
- When the app keeps crashing, or the user stops it in the watch's settings, the workout ends, and comes as `AppStopped` at the
  app's next start.

## The heart rate without a workout

For a page that shows the heart rate, without recording anything:

```csharp
protected override async Task OnInitializedAsync()
{
    Health.HeartRate.HeartRateReceived += OnHeartRate;
    await Health.HeartRate.Start();
}

public void Dispose()
{
    Health.HeartRate.HeartRateReceived -= OnHeartRate;
    _ = Health.HeartRate.Stop();
}

private void OnHeartRate(object? sender, HeartRateReading received)
{
    _ = InvokeAsync(() =>
    {
        reading = received;
        StateHasChanged();
    });
}
```

A `HeartRateReading` has the `HeartRateSample` (`BeatsPerMinute` and `Timestamp`) and whether it is live:

- **Wear OS** measures it for the app, about once a second, and `IsLive` is true. It stops while the app isn't on the screen, and goes on
  by itself when the user comes back.
- ⚠️ **watchOS has no live heart rate for an app without a workout session.** The app gets the last one that the watch recorded in the last
  24 hours, and each new one, which comes every few minutes. `IsLive` is false, and `HeartRate.Timestamp` tells when it was, which the
  app should show.

`Start` throws `PermissionException` when the user hasn't allowed `HealthDataType.HeartRate` ("Permissions"). An Apple Watch tells only that
the user wasn't asked; when the user refused, no reading comes.

### Live on an Apple Watch

There a workout session makes it live. A breathing exercise is a session of the type "mind and body", and with `SaveInHealth` off
HealthKit drops it at the end, so neither Health nor Fitness shows a workout:

```csharp
if (DeviceInfo.Platform == WatchPlatform.watchOS)
{
    await Health.Activity.Start(ActivityType.MindAndBody, options: new WorkoutOptions { SaveInHealth = false });
}

// ... and at the end:
await Health.Activity.End();
```

`Health.HeartRate` then brings a live one every few seconds. The session needs the permission for workouts (`HealthDataType.ExerciseSession`)
and ends another app's workout. An `IWorkoutHandler` gets it as any other.
⚠️ Whether App Store review accepts a workout session for this isn't known: use it for an exercise that the user starts, not for a page that
only shows the heart rate.

### Through the day

An `IHeartRateHandler` gets what the watch measures on its own, also when the app is closed: the watch starts it for that, without its
screen.

```csharp
builder.Services.AddHeartRateHandler<HeartRateLog>();

public sealed class HeartRateLog(IHeartRateStorage storage) : IHeartRateHandler
{
    public Task OnHeartRatesReceivedAsync(IReadOnlyList<HeartRateSample> heartRates, CancellationToken cancellationToken)
    {
        return storage.AddAsync(heartRates, cancellationToken);
    }
}
```

The app's project declares it:

```xml
<PropertyGroup>
  <WatchiousHealthInBackground>true</WatchiousHealthInBackground>
</PropertyGroup>
<ItemGroup>
  <WatchiousEntitlement Include="HealthKitBackgroundDelivery" />
</ItemGroup>
```

and asks with `RequestPermissions(permissions, canRequestBackgroundReadPermission: true)`. From then on the readings come, also after a restart
of the watch.

- Wear OS collects them while the watch sleeps, and brings many at once.
- watchOS wakes the app for them at most once an hour. That counts as one of the four background updates an hour that it gives an app
  with a complication on the active watch face
  ([Apple's documentation](https://developer.apple.com/documentation/healthkit/hkhealthstore/enablebackgrounddelivery(for:frequency:withcompletion:))).
- A batch comes once, also when the handler throws.

## What the user did today

The watch counts the steps, the way on foot, the floors and the energy from midnight on, also while the app is closed.
`Health.Today` has them:

```csharp
protected override async Task OnInitializedAsync()
{
    Health.Today.TotalsReceived += OnTotals;
    var isAllowed = await Health.Today.RequestPermission([DailyTotal.Steps]);
    if (isAllowed)
    {
        await Health.Today.Start([DailyTotal.Steps]);
    }
}

public void Dispose()
{
    Health.Today.TotalsReceived -= OnTotals;
    _ = Health.Today.Stop();
}

private void OnTotals(object? sender, DailyTotals received)
{
    _ = InvokeAsync(() =>
    {
        steps = received.Steps;
        StateHasChanged();
    });
}
```

The totals of now come soon after `Start`, and again when one changes. As with the heart rate, that pauses while the app isn't
on the screen. `Today.Get` returns them once, for a complication or a notification.

| | Wear OS | watchOS |
|---|---|---|
| New totals | while the user walks | ⚠️ when the watch saves them in Health, which it doesn't do at each step |
| Which device counted | this watch | this watch and the iPhone, each step once |
| `EnergyBurned` | ⚠️ with the basal rate, which the user burns without moving too | only by moving, as the Move ring |
| `RequestPermission` | one question for all, and the answer | a question that lists each, and always `true`: HealthKit doesn't tell |

- A total is null until the watch has told it, when the app didn't ask for it, and on an Apple Watch when the user refused it.
- `GetSupported` tells what the watch counts. One without a barometer counts no floors, for example. `Start` leaves out what it
  doesn't count, and throws `FeatureNotSupportedException` when nothing is left.
- `Start` and `Get` throw `PermissionException` when the user hasn't allowed them. An Apple Watch throws it only when the user
  wasn't asked.
- After midnight `Day` is the new day, and the totals start again.

## What an Apple Watch keeps in Health

An Apple Watch keeps records: steps, heart rates, the last nights, the rings. `Health` reads them, adds them up and saves
new ones, with the method names and results of Kebechet.Maui.Health.

⚠️ **Not on Wear OS.** A Wear OS watch keeps no such records. The phone does, in Health Connect, so all of these methods throw
`FeatureNotSupportedException` there. For today's steps on both watches there is [`Health.Today`](#what-the-user-did-today).

```csharp
var today = DateTime.Today;
var week = HealthTimeRange.FromDateTime(today.AddDays(-6), DateTime.Now);

// One question for all that the page needs. Without it, each method asks for its own type.
await Health.RequestPermissions(
[
    MetricDtoExtensions.GetRequiredPermission<StepsDto>(),
    MetricDtoExtensions.GetRequiredPermission<SleepSessionDto>(),
    MetricDtoExtensions.GetRequiredWritePermission<MindfulnessSessionWriteData>(),
]);

var steps = await Health.GetAggregatedHealthDataByCalendarPeriod<StepsDto>(week, CalendarUnit.Day, 1, TimeZoneInfo.Local);
foreach (var day in steps.Buckets)
{
    Console.WriteLine($"{day.StartTime:d}: {day.Value}");
}

var night = HealthTimeRange.FromDateTime(today.AddHours(-6), DateTime.Now);
var sleep = await Health.GetHealthData<SleepSessionDto>(night);
var deep = sleep.Records.SelectMany(session => session.Stages).Where(stage => stage.Type == SleepStageType.Deep);
```

| Type | A record | `GetAggregated…` |
|---|---|---|
| `StepsDto`, `ActiveCaloriesBurnedDto`, `HydrationDto` | steps, active energy or water of a time | the sum |
| `HeartRateDto` | one measurement, or those of a workout: `Samples` has each | the average |
| `RestingHeartRateDto`, `OxygenSaturationDto`, `Vo2MaxDto` | one measurement | the average |
| `HeartRateVariabilitySdnnDto` | one measurement, as the SDNN in milliseconds | the average |
| `SleepSessionDto` | a night or a nap, with its `Stages` | |
| `MindfulnessSessionDto` | one session | |
| `StateOfMindDto` | an emotion or the mood of a day: how pleasant, in which words, and why | |
| `ActivityRingsDto` | the three rings of a day, with their goals | |

Any other type throws `NotSupportedException`, which names these.

- ⚠️ **Add steps up with `GetAggregatedHealthData`, not with the records.** The watch and the iPhone both record them, and only
  Health's own sum counts each step once.
- ⚠️ **The watch deletes old records to save space.** `GetEarliestAccessibleDateTime<SleepSessionDto>()` tells from when on the app can
  read a type. For a longer history the iPhone app reads its own Health and sends the result.
- Several apps may have recorded the same night. `DataOrigin` is the app's bundle id.
- Health has only the phases of a night. The package puts those of one app together, as Kebechet.Maui.Health does on the iPhone: phases
  with more than an hour between them are two sessions. A session belongs to the time in which it begins, and is always whole.
- The parts of `…ByInterval` and `…ByCalendarPeriod` begin at midnight in the time zone that you pass. A part without any record
  is missing.

A result has an `Error` instead of throwing. ⚠️ HealthKit doesn't tell when the user refused a read: the result then has no
records, as if there were none. `ReadHealthDataError.PermissionDenied` means that the user wasn't asked, which happens only with
`shouldCheckPermissions: false`.

### Saving

```csharp
var result = await Health.WriteHealthData(new MindfulnessSessionWriteData { StartTime = started, EndTime = DateTimeOffset.Now });
if (!result.IsSuccess)
{
    message = "Not saved in Health.";
}
```

`MindfulnessSessionWriteData`, `HydrationWriteData` (`Volume` in liters) and `StateOfMindWriteData` can be saved, one or a list.
They come to the iPhone's Health app by themselves. When the user refused, the result's error is
`WriteHealthDataError.PermissionDenied`.

A state of mind has a `Valence` from −1 (very unpleasant) to 1 (very pleasant), and may have words and reasons:

```csharp
await Health.WriteHealthData(new StateOfMindWriteData
{
    Timestamp = DateTimeOffset.Now,
    Kind = StateOfMindKind.MomentaryEmotion,
    Valence = 0.5,
    Labels = [StateOfMindLabel.Calm],
    Associations = [StateOfMindAssociation.Fitness],
});
```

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

`Workout` has the times, pauses and heart rate that the app measured until then, and `Route` the route. `Reason` is `User`
(through `End`), `Phone` (on the iPhone that shows it, see below), `OtherApp`, `PermissionLost`, `System`, `Failed`, or
`AppStopped`: the workout ended while the app was gone, so it
comes at the app's next start, as it was at most 30 seconds before the app stopped. When a handler throws, the same workout comes
again at the next start.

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

## The workout on the phone

The two platforms need the opposite of each other: on Wear OS a finished workout reaches the phone's health data only through the
app, on an Apple Watch by itself. An iPhone can also show the workout while it runs.
[The phone sample](https://github.com/Kebechet/Watchious/tree/main/samples/Watchious.Samples.Phone) has both.

### A finished workout in Health Connect

Health Services doesn't keep a workout, and Health Connect is only on the phone. So send the workout from the handler above, with
[Kebechet.Watchious.Messaging](https://www.nuget.org/packages/Kebechet.Watchious.Messaging):

```csharp
public async Task OnWorkoutEndedAsync(WorkoutEndedEventArgs ended, CancellationToken cancellationToken)
{
    if (OperatingSystem.IsAndroid())
    {
        await messaging.TransferUserInfoAsync(ended.Workout, WorkoutJson.TypeInfo);
    }
}
```

- `TransferUserInfoAsync` gets the workout to the phone also when the phone is out of reach now. When it fails, the handler gets the
  workout again at the app's next start.
- The workout may arrive twice, but always with the same `Id`, and `Activity.Write` below stores it once.
- Use `WorkoutJson.TypeInfo`, not a context of your own: the pauses in `Metadata` have types that such a context doesn't know, and
  the call throws.
- An Android phone app takes the workout with a `WearableListenerService`, which runs also when the app is closed, and writes it
  with [Kebechet.Maui.Health](https://github.com/Kebechet/Maui.Health)'s `Activity.Write`, from its version 8.0.0 on. The energy and the
  distance are records of their own in Health Connect, so the app asks for those too. The sample's `WatchWorkouts.cs` keeps a workout until
  the user has allowed the app to write it.
- The workout's `Device` is the watch. Without it Health Connect would take the workout for one that the user typed in.
- ⚠️ Don't write an Apple Watch's workout on the iPhone: it comes to the Health app from the watch, and would be there twice.
- A route can be too big for a user info. Send it as a file (`TransferFileAsync`).

### Live on the iPhone

```csharp
await Health.Activity.Start(ActivityType.Running, options: new WorkoutOptions { MirrorToPhone = true });
```

watchOS starts the iPhone app in the background and gives it a session of its own. The package sends that session what
`MetricsReceived` has, each time something is measured, as JSON without the values that aren't measured:

```json
{ "workoutId": "…", "title": "Lunch run", "heartRate": 121, "energyBurned": 12.5, "distance": 250, "speed": 2.5 }
```

- The iPhone app calls `MirroredWorkouts.Listen()` of [Kebechet.Maui.Health](https://github.com/Kebechet/Maui.Health) 8.0.0 or newer while
  it starts, and gets a `MirroredWorkout` in `Started`, whose `DataReceived` has the JSON. It needs the HealthKit entitlement and iOS 17.
  The sample's `MainPage.cs` has all of it.
- The iPhone can pause and resume the workout, which the watch app sees in `StateChanged`. When it calls `End`, the watch saves the
  workout, and its handlers get it with the reason `Phone`.
- While the iPhone is out of reach the workout runs as always, and watchOS keeps trying to connect.
- ⚠️ Apple's simulators don't mirror a workout, also not as a pair.
- Nothing happens on Wear OS, which has no such session.

## Permissions

`RequestPermissions` asks for `HealthDataType.ExerciseSession` (workouts, with all that they measure), `HeartRate`,
`ActiveCaloriesBurned` and `Steps`, and on an Apple Watch also for
[what the watch keeps in Health](#what-an-apple-watch-keeps-in-health), all in one question. Any other type throws
`HealthDataTypeNotSupportedException`, in the desktop preview too. What the package can't save, such as steps, is `Unavailable` to write.
Today's totals have [a question of their own](#what-the-user-did-today).

```csharp
var result = await Health.RequestPermissions(
[
    new HealthPermissionDto { HealthDataType = HealthDataType.ExerciseSession, PermissionType = PermissionType.Write },
]);
if (!result.IsSuccess && !result.IsPermissionScreenShown)
{
    // The user refused before, and the watch doesn't ask again. Only its settings help:
    Health.OpenPermissionSettings();
}
```

`GetPermissionStatuses` tells the same without asking the user. What a watch tells differs:

| Status | watchOS | Wear OS |
|---|---|---|
| `Granted`, `Denied` | whether the app may save it | every permission; `Denied` also before the user was asked |
| `NotDetermined` | the user wasn't asked yet to let the app save it | never |
| `Undisclosed` | every read: HealthKit never tells whether an app may read | never |

`OpenPermissionSettings` opens the app's page in the settings of a Wear OS watch. watchOS has no such page that an app can open:
the result's error is `NotSupported`, and the user finds it in the Settings app or in the iPhone's Health app.

⚠️ **In the background**, while the app isn't open and no workout runs, Wear OS from Android 13 lets an app read the heart rate
only with one more permission. The app's project sets `<WatchiousHealthInBackground>true</WatchiousHealthInBackground>`, which
declares it, and the app asks with `RequestPermissions(permissions, canRequestBackgroundReadPermission: true)`;
`BackgroundReadStatus` has the answer. Google Play asks an app why it declares it. watchOS has no such permission, but an entitlement
("Through the day").

## In the preview

`dotnet run -f net10.0` and [live mode](https://github.com/Kebechet/Watchious#preview-inspector-and-live-mode) have a simulated watch,
so a workout page runs there with a debugger. A workout measures the user that the page moves: its `Speed`, its `Route`, and a heart
rate that follows the speed, or the one you pick. It has the activity types, the metrics and the permissions of the platform that the
page shows:

- `Permissions` on the page is the user's answer, also when they refuse. As on the watches, nothing is allowed before the app asks.
- As an Apple Watch it gives live heart rates only during a workout, and otherwise one every five minutes.
- Today's totals begin with 3,000 steps from before the app started. The page's user adds to them with each step, and to the floors never.
- As an Apple Watch it has the sports and the heart rate zones of a workout, for a made-up user of 40 years.
- As an Apple Watch it has made-up records of the last week, the same ones at each start, and keeps what the app saves until it ends.
- An `IHeartRateHandler` gets a minute of heart rates every minute, much more often than on a watch.
- A workout ends with the app, so what the app does after a restart needs an emulator or a watch, and so does
  `WorkoutOptions.MirrorToPhone`.
- It doesn't check the project: `WatchiousWorkoutRoutes` or a missing entitlement shows up only on a watch.

## License

Watchious is MIT-licensed. This package also contains, unchanged, Google's Health Services client library and its
protos (Apache-2.0) and the protobuf runtime it repackages (BSD-3-Clause): `THIRD-PARTY-NOTICES.txt` in the package
lists them, with their licenses.

## More

"Phone messaging, health and push notifications" in the
[Watchious README](https://github.com/Kebechet/Watchious#phone-messaging-health-and-push-notifications).
