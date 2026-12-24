using System.Text.Json;
using System.Text.Json.Serialization;
using Kebechet.Types.Health.Models;

namespace Watchious.Health;

// What the iPhone app gets of a mirrored workout (WorkoutOptions.MirrorToPhone) each time the watch measured something, as JSON
// that the package's README documents. The type, the start and whether it is paused are in the iPhone's own session. A value that
// the watch hasn't measured is left out.
internal sealed record MirroredWorkout(
    // The Id of the WorkoutDto at the end.
    string WorkoutId,
    string? Title,
    double? HeartRate,
    double? EnergyBurned,
    double? Distance,
    double? Speed)
{
    public static MirroredWorkout From(WorkoutSession session, WorkoutMetrics metrics)
    {
        return new MirroredWorkout(session.Id, session.Title, metrics.HeartRate, metrics.EnergyBurned, metrics.Distance, metrics.Speed);
    }

    public byte[] ToJson()
    {
        return JsonSerializer.SerializeToUtf8Bytes(this, MirroredWorkoutJsonContext.Default.MirroredWorkout);
    }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(MirroredWorkout))]
internal sealed partial class MirroredWorkoutJsonContext : JsonSerializerContext;
