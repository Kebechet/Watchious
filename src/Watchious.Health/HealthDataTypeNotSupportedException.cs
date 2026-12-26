using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

/// <summary>
/// IHealthService.RequestPermissions was asked for health data that the watch's health service, or this package, doesn't offer.
/// </summary>
/// <remarks>Reported as an exception, since such a permission could only look granted.</remarks>
public sealed class HealthDataTypeNotSupportedException : NotSupportedException
{
    internal HealthDataTypeNotSupportedException(IReadOnlyList<HealthDataType> dataTypes, string platform, IEnumerable<HealthDataType> supported)
        : base($"{string.Join(", ", dataTypes)} isn't supported on {platform}. Supported: {string.Join(", ", supported)}.")
    {
        DataTypes = dataTypes;
        Platform = platform;
    }

    /// <summary>The types of data that aren't offered.</summary>
    public IReadOnlyList<HealthDataType> DataTypes { get; }

    /// <summary>Where the app runs: "Wear OS", "watchOS", or "the desktop preview".</summary>
    public string Platform { get; }
}
