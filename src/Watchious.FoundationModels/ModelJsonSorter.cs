using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Watchious.FoundationModels;

// Apple's framework gives the properties of an answer and of a call's arguments in any order. System.Text.Json wants the one that tells the
// types of a union apart first.
internal sealed class ModelJsonSorter
{
    private static readonly JsonWriterOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly HashSet<string> _first;

    public ModelJsonSorter(ModelSchema schema)
    {
        var constants = schema.Types.Where(type => type.Choices?.Count == 1).Select(type => type.Name).ToHashSet();
        _first = schema.Types.Append(schema.Root)
            .SelectMany(type => type.Properties ?? [])
            .Where(property => property.Part.Reference is not null && constants.Contains(property.Part.Reference))
            .Select(property => property.Name)
            .ToHashSet();
    }

    public string Sort(string json)
    {
        if (_first.Count == 0)
        {
            return json;
        }

        var buffer = new ArrayBufferWriter<byte>();
        using var document = JsonDocument.Parse(json);
        using (var writer = new Utf8JsonWriter(buffer, Options))
        {
            Write(document.RootElement, writer);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private void Write(JsonElement element, Utf8JsonWriter writer)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject().OrderBy(property => _first.Contains(property.Name) ? 0 : 1))
                {
                    writer.WritePropertyName(property.Name);
                    Write(property.Value, writer);
                }

                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    Write(item, writer);
                }

                writer.WriteEndArray();
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }
}
