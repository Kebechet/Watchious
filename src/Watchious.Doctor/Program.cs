using Watchious.Doctor;
using Watchious.Doctor.AppIntents;
using Watchious.Doctor.Glance;
using Watchious.Doctor.Signing;
using Watchious.Doctor.WatchFace;

// dotnet Watchious.Doctor.dll sign <settings file>: finds what signs a build for a real Apple Watch, and writes it to the
// file that the settings name (Watchious.Sdk.watchOS.Signing.targets).
if (args[0] == "sign")
{
    var signing = SigningSettings.Read(args[1]);
    var signature = await new SigningCommand(new CommandRunner(), signing, TimeProvider.System, Console.Out).RunAsync();
    await File.WriteAllLinesAsync(signing.Result, signature.Lines);
    return 0;
}

// dotnet Watchious.Doctor.dll glance <settings file>: writes the files of the app's complications, cards and controls
// (Kebechet.Watchious.Glance.targets).
if (args[0] == "glance")
{
    return GlanceCommand.Run(GlanceSettings.Read(args[1]), Console.Out);
}

// dotnet Watchious.Doctor.dll watch-face <settings file>: builds the app's watch face for Wear OS (Kebechet.Watchious.Glance.WatchFace.targets).
if (args[0] == "watch-face")
{
    using var handler = new SocketsHttpHandler();
    var validator = new WatchFaceValidator(handler, WatchFaceValidator.DefaultFolder);
    return await new WatchFaceCommand(new CommandRunner(), validator, WatchFaceSettings.Read(args[1]), Console.Out).RunAsync();
}

// dotnet Watchious.Doctor.dll app-intents <settings file>: checks the app's intents and writes their Swift and their texts
// (Kebechet.Watchious.AppIntents.targets).
if (args[0] == "app-intents")
{
    return AppIntentsCommand.Run(AppIntentsSettings.Read(args[1]), Console.Out);
}

// dotnet Watchious.Doctor.dll <settings file>: checks what the app's builds need, one line per check. The settings file
// (key=value lines) comes from Watchious.Sdk.Doctor.targets. A failed check is printed in MSBuild's error format, which
// the build shows as an error of the app's project.
var settings = DoctorSettings.Read(args[0]);
var doctor = new EnvironmentDoctor(new CommandRunner(), settings, OperatingSystem.IsMacOS(), TimeProvider.System);

var area = string.Empty;
var hasFailure = false;
await foreach (var result in doctor.CheckAsync())
{
    if (result.Area != area)
    {
        area = result.Area;
        Console.WriteLine($"{area}:");
    }

    switch (result.Outcome)
    {
        case CheckOutcome.Passed:
            Console.WriteLine($"  OK    {result.Text}");
            break;
        case CheckOutcome.Note:
            Console.WriteLine($"  note  {result.Text}");
            break;
        default:
            hasFailure = true;
            Console.WriteLine($"{settings.Project} : error WATCHIOUS{result.Code}: {result.Area}: {result.Text} ({settings.HelpLink}{result.Code})");
            break;
    }
}

if (hasFailure)
{
    return 1;
}

Console.WriteLine("Everything is there.");
return 0;
