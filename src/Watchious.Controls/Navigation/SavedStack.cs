using System.Text.Json.Serialization;

namespace Watchious.Navigation;

// The stack of pages as the host keeps it for the next process, the root page first.
internal sealed record SavedStack(IReadOnlyList<SavedPage> Pages);

internal sealed record SavedPage(
    string Route,
    IReadOnlyDictionary<string, string>? State,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool IsModal = false);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(SavedStack))]
internal sealed partial class SavedStackJsonContext : JsonSerializerContext;
