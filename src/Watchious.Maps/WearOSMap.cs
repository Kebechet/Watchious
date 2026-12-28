using System.Globalization;
using Watchious.Essentials;

namespace Watchious.Maps;

// The links that Google Maps and other map apps take: https://developers.google.com/maps/documentation/urls/android-intents
internal sealed class WearOSMap(ILauncher launcher) : MapService
{
    protected override Task<bool> OpenPointAsync(double latitude, double longitude, MapLaunchOptions options)
    {
        var point = string.Create(CultureInfo.InvariantCulture, $"{latitude:0.#######},{longitude:0.#######}");
        if (options.NavigationMode != NavigationMode.None)
        {
            return NavigateAsync(point, options);
        }

        var label = string.IsNullOrWhiteSpace(options.Name) ? "" : $"({Uri.EscapeDataString(options.Name)})";
        return launcher.OpenAsync(new Uri($"geo:{point}?q={point}{label}"));
    }

    // Without the name, which only a point can have in these links.
    protected override Task<bool> OpenSearchAsync(string search, MapLaunchOptions options)
    {
        var escaped = Uri.EscapeDataString(search);
        return options.NavigationMode == NavigationMode.None
            ? launcher.OpenAsync(new Uri($"geo:0,0?q={escaped}"))
            : NavigateAsync(escaped, options);
    }

    private Task<bool> NavigateAsync(string destination, MapLaunchOptions options)
    {
        var mode = options.NavigationMode switch
        {
            NavigationMode.Bicycling => "&mode=b",
            NavigationMode.Driving => "&mode=d",
            NavigationMode.Walking => "&mode=w",
            _ => "",
        };
        return launcher.OpenAsync(new Uri($"google.navigation:q={destination}{mode}"));
    }
}
