# Kebechet.Watchious.Glance

Complications for [Watchious](https://github.com/Kebechet/Watchious), a .NET MAUI alternative for Wear OS and watchOS, using the
Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as native SwiftUI on Apple Watch and
native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

Something of the app on the watch face, and in the Smart Stack of an Apple Watch: a text, a ring, an icon, or a time that
counts. The app says in C# what it is, once for both watches. The watch keeps it and shows it while the app is closed, on Wear
OS through a complication data source and on an Apple Watch through a WidgetKit extension. The build makes both, and the app
needs no Kotlin or Swift.

## When an app needs it

When it has something that the user wants to see without opening the app. The SDK doesn't add this package: the app references
it at the SDK's version, `$(WatchiousVersion)`, and names its complications, which the watch lists without starting the app:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.Glance" Version="$(WatchiousVersion)" />
  <WatchiousComplication Include="steps" Title="Steps" Types="ShortText;RangedValue" Icon="Walk" />
</ItemGroup>
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off and give `Kebechet.Watchious.Glance`
a `PackageVersion` there at the SDK's version, written out (a library project has no `$(WatchiousVersion)`). Nothing reports it
left at an older version, so an update of the SDK changes it too.

A class of the app says what the complication shows. It gets the app's services in its constructor:

```csharp
using Watchious.Controls;
using Watchious.Glance;

public sealed class StepsComplication(Steps steps) : IComplicationProvider
{
    public async Task<IReadOnlyList<ComplicationEntry>> GetEntriesAsync(CancellationToken cancellationToken)
    {
        var today = await steps.CountTodayAsync(cancellationToken);
        return [new($"{today:N0}") { Icon = Icon.Walk, Value = today, Through = 10_000, Route = "/week" }];
    }
}
```

`WatchiousProgram.cs` adds it:

```csharp
using Watchious.Glance;

builder.AddComplication<StepsComplication>("steps");
```

Then a page or service injects `IComplications` and calls `UpdateAsync("steps")` when there is something new to show.

⚠️ **For a real Apple Watch**, the extension needs an App ID and a provisioning profile of its own, and both App IDs an App
Group.

## More

The types and what each needs, several entries for later, times that count, other languages and signing: "Complications" on
Watchious's page [Outside the app's
pages](https://github.com/Kebechet/Watchious/blob/main/docs/system-integration.md#complications).
