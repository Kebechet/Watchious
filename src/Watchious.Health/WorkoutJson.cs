using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Kebechet.Types.Health.Models.Metrics;

namespace Watchious.Health;

/// <summary>Reads and writes a WorkoutDto as JSON, such as for the phone.</summary>
/// <remarks>
/// <code>
/// await PhoneMessaging.TransferUserInfoAsync(ended.Workout, WorkoutJson.TypeInfo);
/// </code>
/// A context of the app's own needs more than the WorkoutDto: its Metadata has values of type object, for which NativeAOT and a
/// trimmed app need each type too.
/// </remarks>
public static class WorkoutJson
{
    /// <summary>How a WorkoutDto is written as JSON.</summary>
    public static JsonTypeInfo<WorkoutDto> TypeInfo => WorkoutJsonContext.Default.WorkoutDto;
}

[JsonSerializable(typeof(WorkoutDto))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(double))]
[JsonSerializable(typeof(string))]
internal sealed partial class WorkoutJsonContext : JsonSerializerContext;
