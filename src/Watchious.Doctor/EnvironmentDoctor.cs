namespace Watchious.Doctor;

/// <summary>Runs every check that the app's target frameworks call for. None of them stops the others.</summary>
public sealed class EnvironmentDoctor(ICommandRunner runner, DoctorSettings settings, bool isMac, TimeProvider time)
{
    public async IAsyncEnumerable<CheckResult> CheckAsync()
    {
        var dotnet = new DotNet(runner, settings);
        var hasSdk = true;
        await foreach (var result in new DotNetChecks(dotnet, settings).CheckAsync())
        {
            hasSdk &= result.Outcome != CheckOutcome.Failed;
            yield return result;
        }

        var wearOS = settings.TargetFrameworkOf("android");
        if (wearOS is not null && hasSdk)
        {
            await foreach (var result in new WearOSChecks(runner, dotnet, settings, wearOS).CheckAsync())
            {
                yield return result;
            }
        }

        // The template's project leaves watchOS out where nothing can build it.
        var watchOS = settings.TargetFrameworkOf("watchos");
        if (watchOS is null && !isMac && settings.RemoteMac is null)
        {
            yield return CheckResult.Note("watchOS", "not checked, as it needs a Mac. Name one that you can reach with ssh: -p:WatchiousRemoteMac=user@host");
        }
        else if (watchOS is not null)
        {
            await foreach (var result in new MacChecks(runner, settings, watchOS, isMac, time).CheckAsync())
            {
                yield return result;
            }
        }
    }
}
