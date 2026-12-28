using System.Text.Json.Serialization;

namespace Watchious.Health;

// What HealthKitRecords and HealthKitAppleWorkouts exchange with the watch's Swift code.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(IReadOnlyList<HealthSample>))]
[JsonSerializable(typeof(IReadOnlyList<HealthSum>))]
[JsonSerializable(typeof(IReadOnlyList<string>))]
[JsonSerializable(typeof(IReadOnlyList<double>))]
[JsonSerializable(typeof(IReadOnlyList<AppleWorkoutRecord>))]
[JsonSerializable(typeof(IReadOnlyList<HeartRateZoneRecord>))]
internal sealed partial class HealthRecordsJson : JsonSerializerContext;
