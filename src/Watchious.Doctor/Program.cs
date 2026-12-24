using Watchious.Doctor;

// dotnet Watchious.Doctor.dll <settings file>: checks what the app's builds need, one line per check. The settings file
// (key=value lines) comes from Watchious.Sdk.Doctor.targets. A failed check is printed in MSBuild's error format, which
// the build shows as an error of the app's project.
if (OperatingSystem.IsWindows())
{
    StandardHandles.KeepFromChildProcesses();
}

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
