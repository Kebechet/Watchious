# Kebechet.Watchious.Testing

Tests for the screens of a [Watchious](https://github.com/Kebechet/Watchious) app: a .NET MAUI alternative for Wear OS and
watchOS, using the Blazor rendering engine.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

`TestWatch` starts the whole app in the test's process, without a watch, an emulator or a window. The test finds controls by what
the user sees, taps them, and looks at what the app shows then:

```csharp
[Fact]
public async Task PlusOne_Counts()
{
    await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp);

    await watch.Find<Button>("+1").TapAsync();

    watch.Find<Label>("Count: 1");
}
```

`RemoteWatch` runs the same test with a Debug build of the app on a Wear OS watch or emulator, in the watchOS simulator or on an Apple
Watch:

```csharp
await using var watch = await RemoteWatch.StartAsync(new WearOSApp("com.companyname.mywatchapp"));
```

Its `TakeScreenshotAsync` also saves what the watch shows, as a picture that Google Play and the App Store take.

In a `TestWatch` the app's pages, services and navigation are the real ones. The watch APIs are stand-ins that the test sets, the same as in the
[preview](https://github.com/Kebechet/Watchious#the-simulated-watch): the battery, the heart rate, the user's way, the phone, and
the answer to a permission question.

## When an app needs it

When its tests shall cover the pages and not only the services behind them. How a control is drawn is the platform's own matter, which no
test sees.

## A test project

`dotnet new watchious -n MyWatchApp --tests` makes an app together with one, in xUnit. NUnit and MSTest work as well. The test project of an
app that is there already targets `net10.0` and references the app, whose preview build it runs:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.Testing" Version="0.3.1-preview.1" />
  <ProjectReference Include="..\MyWatchApp\MyWatchApp.csproj" SetTargetFramework="TargetFramework=net10.0" />
</ItemGroup>
```

⚠️ Its version must be the one of the app's `Kebechet.Watchious.Sdk`. With another one the restore fails (`NU1107`).

[Testing an app](https://github.com/Kebechet/Watchious#testing-an-app) in the repository's README has everything that a test can do.
