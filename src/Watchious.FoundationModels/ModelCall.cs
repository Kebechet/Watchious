using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Watchious.FoundationModels;

// The model wants to know what a function of the app returns. The arguments are JSON.
internal sealed record ModelCall(string Id, string Function, string Arguments)
{
    // Without the white space that the default options add, as the model would have to read it.
    private static readonly JsonSerializerOptions Json = new(AIJsonUtilities.DefaultOptions) { WriteIndented = false };

    public FunctionCallContent CreateContent()
    {
        return FunctionCallContent.CreateFromParsedArguments(Arguments, Id, Function, ReadArguments);
    }

    public static string WriteArguments(IDictionary<string, object?>? arguments)
    {
        return JsonSerializer.Serialize(
            arguments ?? new Dictionary<string, object?>(), Json.GetTypeInfo(typeof(IDictionary<string, object?>)));
    }

    // A text goes to the model without the quotes of JSON.
    public static string WriteResult(object? result)
    {
        if (result is null)
        {
            return "";
        }

        var json = JsonSerializer.SerializeToElement(result, Json.GetTypeInfo(typeof(object)));
        return json.ValueKind == JsonValueKind.String ? json.GetString()! : json.GetRawText();
    }

    private static IDictionary<string, object?>? ReadArguments(string json)
    {
        return (IDictionary<string, object?>?)JsonSerializer.Deserialize(json, Json.GetTypeInfo(typeof(IDictionary<string, object?>)));
    }
}
