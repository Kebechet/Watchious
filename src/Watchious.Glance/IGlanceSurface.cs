using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Glance;

// Where the watch reads what C# has written, as it does so without the app: one for the complications, one for the cards and one for the
// toggles.
internal interface IGlanceSurface
{
    // What Show got for the id the last time, also in an earlier run of the app. Null for none.
    string? Read(string id);

    // Keeps it (ComplicationData or GlanceCardData as JSON) and asks the watch to draw it again.
    void Show(string id, string data);
}

internal interface IControlSurface : IGlanceSurface
{
    // From now on, a tap on a toggle calls set with its id and what the user wants. The task never fails.
    void Listen(Func<string, bool, Task> set);
}

internal static class GlanceSurface
{
    public static IGlanceSurface CreateForComplications(IServiceProvider services)
    {
        var declarations = ComplicationDeclaration.All;
        var watchFace = services.GetService<ISimulatedWatchFace>();
        return CreateOnWatch(services, declarations is not null, "complications", "<WatchiousComplication>")
            ?? new SimulatedGlanceSurface((id, data) =>
                watchFace?.ShowComplication(id, ComplicationDeclaration.NamesOfTypes(declarations, id), data));
    }

    public static IGlanceSurface CreateForCards(IServiceProvider services)
    {
        var watchFace = services.GetService<ISimulatedWatchFace>();
        return CreateOnWatch(services, GlanceCards.AllOfTheProject is not null, "cards", "<WatchiousGlanceCard>")
            ?? new SimulatedGlanceSurface((id, data) => watchFace?.ShowCard(id, data));
    }

    // Nobody shows them on Wear OS, nor beside the preview's Wear OS watch.
    public static IControlSurface CreateForControls(IServiceProvider services)
    {
#if !ANDROID
        if (OperatingSystem.IsIOS())
        {
            if (ControlToggles.AllOfTheProject is not null)
            {
                return new AppleControlSurface();
            }

            WarnOfMissing(services, "toggles", "<WatchiousControlWidget IsToggle=\"true\">");
        }

#endif
        var isAppleWatch = services.GetService<ISimulatedWatch>()?.IsAppleWatch == true;
        return new SimulatedControlSurface(isAppleWatch ? services.GetService<ISimulatedWatchFace>() : null);
    }

    // Null in the preview and in tests, which run on a desktop. The watchOS build runs .NET for iOS's runtime, which reports iOS.
    private static IGlanceSurface? CreateOnWatch(IServiceProvider services, bool isInProject, string kind, string item)
    {
        if (!OperatingSystem.IsAndroid() && !OperatingSystem.IsIOS())
        {
            return null;
        }

        if (!isInProject)
        {
            WarnOfMissing(services, kind, item);
            return new SimulatedGlanceSurface((_, _) => { });
        }

#if ANDROID
        return new WearOS.WearOSGlanceSurface(kind);
#else
        return new AppleGlanceSurface(kind);
#endif
    }

    private static void WarnOfMissing(IServiceProvider services, string kind, string item)
    {
        services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(IGlanceSurface))
            .LogWarning("The watch can't show the app's {Kind}: its project has no {Item}.", kind, item);
    }
}

// The preview's page draws them. It keeps nothing, so that each run of the app asks all providers.
internal sealed class SimulatedGlanceSurface(Action<string, string> show) : IGlanceSurface
{
    public string? Read(string id)
    {
        return null;
    }

    public void Show(string id, string data)
    {
        show(id, data);
    }
}

// The same for the toggles, which the page can tap too. Null where there is no page with them.
internal sealed class SimulatedControlSurface(ISimulatedWatchFace? watchFace) : IControlSurface
{
    public string? Read(string id)
    {
        return null;
    }

    public void Show(string id, string data)
    {
        watchFace?.ShowToggle(id, data);
    }

    public void Listen(Func<string, bool, Task> set)
    {
        watchFace?.ListenToToggles(set);
    }
}
