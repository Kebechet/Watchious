using System.Text.Json.Serialization;

namespace Watchious.Health;

// What HealthKitRecords exchanges with the watch's Swift code.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(IReadOnlyList<HealthSample>))]
[JsonSerializable(typeof(IReadOnlyList<HealthSum>))]
[JsonSerializable(typeof(IReadOnlyList<string>))]
[JsonSerializable(typeof(IReadOnlyList<double>))]
internal sealed partial class HealthRecordsJson : JsonSerializerContext;
