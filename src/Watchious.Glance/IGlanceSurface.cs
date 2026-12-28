using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Glance;

// Where the watch reads what C# has written, as it does so without the app: one for the complications and one for the cards.
internal interface IGlanceSurface
{
    // What Show got for the id the last time, also in an earlier run of the app. Null for none.
    string? Read(string id);

    // Keeps it (ComplicationData or GlanceCardData as JSON) and asks the watch to draw it again.
    void Show(string id, string data);
}

internal static class GlanceSurface
{
    public static IGlanceSurface CreateForComplications(IServiceProvider services)
    {
        var declarations = ComplicationDeclaration.All;
        var watchFace = services.GetService<ISimulatedWatchFace>();
        return CreateOnWatch(services, declarations is not null, "complications", "<WatchiousComplication>")
            ?? new SimulatedGlanceSurface((id, data) =>
            {
                var types = declarations?.FirstOrDefault(declaration => declaration.Id == id)?.Types ?? [ComplicationType.ShortText];
                watchFace?.ShowComplication(id, [.. types.Select(type => type.ToString())], data);
            });
    }

    public static IGlanceSurface CreateForCards(IServiceProvider services)
    {
        var watchFace = services.GetService<ISimulatedWatchFace>();
        return CreateOnWatch(services, GlanceCards.AllOfTheProject is not null, "cards", "<WatchiousGlanceCard>")
            ?? new SimulatedGlanceSurface((id, data) => watchFace?.ShowCard(id, data));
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
            services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(IGlanceSurface))
                .LogWarning("The watch can't show the app's {Kind}: its project has no {Item}.", kind, item);
            return new SimulatedGlanceSurface((_, _) => { });
        }

#if ANDROID
        return new WearOS.WearOSGlanceSurface(kind);
#else
        return new AppleGlanceSurface(kind);
#endif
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
