# Kebechet.Watchious.AppIntents

Lets Siri and the Shortcuts app of an Apple Watch run the C# of a [Watchious](https://github.com/Kebechet/Watchious) app. Watchious is a .NET MAUI
alternative for Wear OS and watchOS, using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders
it as native SwiftUI on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

Apple's [App Intents](https://developer.apple.com/documentation/appintents) from C#: "Add a glass of water in MyWatchApp" runs a class of the
app, also while the app is closed, and Siri says its answer. The project names the intents, and the build writes the Swift for them. Wear OS has
nothing of the kind, so nobody runs them there.

## When an app needs it

For something that a user does often, and would rather say than look for in the app. The SDK doesn't add this package: the app references it at
the SDK's version, `$(WatchiousVersion)`, and names its intents:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.AppIntents" Version="$(WatchiousVersion)" />
  <WatchiousAppIntent Include="add_water" Title="Add water" Phrases="Add a glass of water in {app}" Icon="Drop" />
</ItemGroup>
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off and give `Kebechet.Watchious.AppIntents` a
`PackageVersion` there at the SDK's version, written out (a library project has no `$(WatchiousVersion)`). Nothing reports it left at an
older version, so an update of the SDK changes it too.

A class of the app does it:

```csharp
using Watchious.AppIntents;

public sealed class AddWater(Water water) : IAppIntent
{
    public async Task<AppIntentResult> PerformAsync(CancellationToken cancellationToken)
    {
        var glasses = await water.AddGlassAsync(cancellationToken);
        return new AppIntentResult($"That makes {glasses} glasses today.");
    }
}
```

```csharp
builder.AddAppIntent<AddWater>("add_water");
```

One with `OpensApp="true" ActionButton="StartWorkout"` is also a workout for the Action button of an Apple Watch Ultra, and `IActionButton`
says what the next press does.

## More

[Siri and Shortcuts](https://github.com/Kebechet/Watchious/blob/main/docs/system-integration.md#siri-and-shortcuts), and
[workouts on the Action button](https://github.com/Kebechet/Watchious/blob/main/docs/system-integration.md#workouts-on-the-action-button).
