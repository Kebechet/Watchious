using System.Text.Json.Serialization;
using Watchious.Essentials;

namespace Watchious.Preview;

// What IDeviceInfo says of the watch: a live host's own, or the preview's.
internal sealed record PreviewDevice
{
    public string Manufacturer { get; init; } = "Watchious";

    public string Model { get; init; } = "Preview";

    public string Name { get; init; } = "Preview";

    // "16" or "27.2.1".
    public string SystemVersion { get; init; } = Environment.Version.ToString();

    public bool IsVirtual { get; init; } = true;

    [JsonConverter(typeof(JsonStringEnumConverter<WatchSide>))]
    public WatchSide? WristSide { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter<WatchSide>))]
    public WatchSide? CrownSide { get; init; }

    // The extra ones of IHardwareButtons, each with its number: {"button": 0, "label": "Top right", "x": 212.5, "y": 58.2}.
    public IReadOnlyList<HardwareButtonInfo> HardwareButtons { get; init; } = [];

    public static PreviewDevice Default(PreviewPlatform platform)
    {
        return platform == PreviewPlatform.watchOS
            ? new PreviewDevice { WristSide = WatchSide.Left, CrownSide = WatchSide.Right }
            : new PreviewDevice();
    }
}
