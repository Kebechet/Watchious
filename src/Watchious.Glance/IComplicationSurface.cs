using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Glance;

// Where the watch faces read what C# has written, as they do it without the app.
internal interface IComplicationSurface
{
    // What Show got for the complication the last time, also in an earlier run of the app. Null for none.
    string? Read(string id);

    // Keeps it (ComplicationData as JSON) and asks the watch faces to draw the complication again.
    void Show(string id, string data);
}

internal static class ComplicationSurface
{
    public static IComplicationSurface Create(IServiceProvider services)
    {
        // The watchOS build runs .NET for iOS's runtime, which reports iOS; the preview and tests run on a desktop.
        var isOnWatch = OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();
        if (isOnWatch && ComplicationDeclaration.All is null)
        {
            services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(IComplications))
                .LogWarning("No watch face can show the app's complications: its project has no <WatchiousComplication>.");
            return new SimulatedComplicationSurface(watchFace: null);
        }

#if ANDROID
        return new WearOS.WearOSComplicationSurface();
#else
        return isOnWatch ? new AppleComplicationSurface() : new SimulatedComplicationSurface(services.GetService<ISimulatedWatchFace>());
#endif
    }
}

// The preview's page draws them. It keeps nothing, so that each run of the app asks all providers.
internal sealed class SimulatedComplicationSurface(ISimulatedWatchFace? watchFace) : IComplicationSurface
{
    public string? Read(string id)
    {
        return null;
    }

    public void Show(string id, string data)
    {
        var types = ComplicationDeclaration.All?.FirstOrDefault(declaration => declaration.Id == id)?.Types ?? [ComplicationType.ShortText];
        watchFace?.Show(id, [.. types.Select(type => type.ToString())], data);
    }
}
