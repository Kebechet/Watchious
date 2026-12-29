using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Watchious.Samples.Counter;

// The model fills it: the descriptions are for the model.
internal sealed record SuggestedWorkout(
    [property: Description("At most three words.")] string Name,
    [property: Description("How long it takes, all in all.")] int Minutes,
    [property: Description("Two to four exercises, each in a few words.")] string[] Exercises);

// Without reflection, as on an Apple Watch, System.Text.Json knows only the types that are listed here.
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(SuggestedWorkout))]
internal sealed partial class SuggestedWorkoutJson : JsonSerializerContext;
