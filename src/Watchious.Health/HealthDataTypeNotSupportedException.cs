using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

// IHealthService.RequestPermissions was asked for health data that the watch's health service, or this package, doesn't
// offer. Reported as an exception, since such a permission could only look granted.
public sealed class HealthDataTypeNotSupportedException : NotSupportedException
{
    internal HealthDataTypeNotSupportedException(IReadOnlyList<HealthDataType> dataTypes, string platform, IEnumerable<HealthDataType> supported)
        : base($"{string.Join(", ", dataTypes)} isn't supported on {platform}. Supported: {string.Join(", ", supported)}.")
    {
        DataTypes = dataTypes;
        Platform = platform;
    }

    public IReadOnlyList<HealthDataType> DataTypes { get; }

    // "Wear OS", "watchOS", or "the desktop preview".
    public string Platform { get; }
}
