# Kebechet.Watchious.Glance

Complications, Tiles, Smart Stack cards, controls and a watch face for [Watchious](https://github.com/Kebechet/Watchious), a .NET MAUI alternative for Wear OS and watchOS, using the
Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as native SwiftUI on Apple Watch and
native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

Something of the app outside of its pages, which the app says in C#, once for both watches:

- **A complication** on the watch face: a text, a ring, an icon, or a time that counts.
- **A card**, which is a Tile on Wear OS and is in the Smart Stack of an Apple Watch: a title with a ring, a text or up to three
  rows, and up to two buttons that open pages of the app. It can say when an Apple Watch should show it by itself.
- **A control** in the Control Center of an Apple Watch: a button that opens a page or runs one of the app's App Intents, or a
  switch, which turns something on or off without opening the app. Wear OS has no place for them.
- **A watch face** for Wear OS 6 and later, an XML file in Google's Watch Face Format, with the app's complications in it. Apple lets no
  app make one.

The watch keeps them and shows them while the app is closed, on Wear OS through its services for Tiles and complications, and on
an Apple Watch through a WidgetKit extension. The build makes both, and the app needs no Kotlin or Swift.

## When an app needs it

When it has something that the user wants to see without opening the app. The SDK doesn't add this package: the app references
it at the SDK's version, `$(WatchiousVersion)`, and names its complications and cards, which the watch lists without starting the
app:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.Glance" Version="$(WatchiousVersion)" />
  <WatchiousComplication Include="steps" Title="Steps" Types="ShortText;RangedValue" Icon="Walk" />
  <WatchiousGlanceCard Include="steps" Title="Steps" Icon="Walk" PreviewText="6,240" PreviewValue="0.6" />
</ItemGroup>
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off and give `Kebechet.Watchious.Glance`
a `PackageVersion` there at the SDK's version, written out (a library project has no `$(WatchiousVersion)`). Nothing reports it
left at an older version, so an update of the SDK changes it too.

A class of the app says what each of them shows. It gets the app's services in its constructor:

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

public sealed class StepsCard(Steps steps) : IGlanceCardProvider
{
    public async Task<IReadOnlyList<GlanceCard>> GetCardsAsync(CancellationToken cancellationToken)
    {
        var today = await steps.CountTodayAsync(cancellationToken);
        return
        [
            new("Steps")
            {
                Icon = Icon.Walk, Value = today, Through = 10_000, ValueText = $"{today:N0}", Body = "of 10,000",
                Buttons = [new("Week", "/week") { Icon = Icon.Calendar }],
            },
        ];
    }
}
```

`WatchiousProgram.cs` adds them:

```csharp
using Watchious.Glance;

builder.AddComplication<StepsComplication>("steps");
builder.AddGlanceCard<StepsCard>("steps");
```

Then a page or service injects `IComplications` or `IGlanceCards` and calls `UpdateAsync("steps")` when there is something new
to show.

A control that opens a page needs no C# at all. A switch has a class with its state, an `IControlToggle`, which
`builder.AddControlToggle<RemindersToggle>("reminders")` adds:

```xml
<ItemGroup>
  <WatchiousControlWidget Include="week" Title="Week" Icon="Calendar" Route="/week" />
  <WatchiousControlWidget Include="reminders" Title="Reminders" Icon="Bell" OffAppleSymbol="bell.slash.fill" IsToggle="true" />
</ItemGroup>
```

A watch face is a folder of the app's project, which the build turns into a face and puts into the app. The watch installs it with the app,
and `IWatchFace`, which `builder.AddWatchFace()` adds, makes it the active one:

```xml
<WatchiousWatchFace Include="Platforms/WearOS/WatchFace" Title="Steps" />
```

⚠️ **For a real Apple Watch**, the extension needs an App ID and a provisioning profile of its own, and both App IDs an App
Group.

## More

The types of a complication, what is on a card, several entries for later, times that count, other languages and signing:
[Complications](https://github.com/Kebechet/Watchious/blob/main/docs/system-integration.md#complications),
[Cards](https://github.com/Kebechet/Watchious/blob/main/docs/system-integration.md#cards),
[Controls](https://github.com/Kebechet/Watchious/blob/main/docs/system-integration.md#controls-in-the-control-center) and
[A watch face for Wear OS](https://github.com/Kebechet/Watchious/blob/main/docs/system-integration.md#a-watch-face-for-wear-os) on
Watchious's page "Outside the app's pages".
