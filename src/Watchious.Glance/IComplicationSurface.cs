using Microsoft.Extensions.DependencyInjection;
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
#if ANDROID
        return new WearOS.WearOSComplicationSurface();
#else
        // The watchOS build runs .NET for iOS's runtime, which reports iOS; the preview and tests run on a desktop.
        return OperatingSystem.IsIOS() ? new AppleComplicationSurface() : new SimulatedComplicationSurface(services.GetService<ISimulatedWatchFace>());
#endif
    }
}

#if !ANDROID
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
#endif
