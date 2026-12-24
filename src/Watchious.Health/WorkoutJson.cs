using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Kebechet.Types.Health.Models.Metrics;

namespace Watchious.Health;

// For a WorkoutDto as JSON, such as for the phone:
//     await PhoneMessaging.TransferUserInfoAsync(ended.Workout, WorkoutJson.TypeInfo);
// A context of the app's own needs more than the WorkoutDto: its Metadata has values of type object, for which NativeAOT and a
// trimmed app need each type too.
public static class WorkoutJson
{
    public static JsonTypeInfo<WorkoutDto> TypeInfo => WorkoutJsonContext.Default.WorkoutDto;
}

[JsonSerializable(typeof(WorkoutDto))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(double))]
[JsonSerializable(typeof(string))]
internal sealed partial class WorkoutJsonContext : JsonSerializerContext;
