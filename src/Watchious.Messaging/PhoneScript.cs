using System.Text.Json;

namespace Watchious.Messaging;

// What the simulated phone does by itself, from the app project's Simulation/phone.json:
//     {
//       "applicationContext": { "units": "km" },
//       "answers": [{ "when": { "question": "How are you?" }, "reply": { "answer": "Fine" } }]
//     }
internal sealed class PhoneScript
{
    private static readonly JsonDocumentOptions Options = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    private readonly List<(Dictionary<string, string> When, Dictionary<string, string> Reply)> _answers = [];

    public static PhoneScript Empty { get; } = new();

    public Dictionary<string, string>? ApplicationContext { get; private init; }

    public static PhoneScript Parse(string json)
    {
        using var document = JsonDocument.Parse(json, Options);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("It has to be an object with \"applicationContext\" and \"answers\".");
        }

        var script = new PhoneScript { ApplicationContext = root.TryGetProperty("applicationContext", out var context) ? ReadValues(context, "applicationContext") : null };
        if (!root.TryGetProperty("answers", out var answers))
        {
            return script;
        }

        if (answers.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("\"answers\" has to be a list.");
        }

        foreach (var answer in answers.EnumerateArray())
        {
            if (answer.ValueKind != JsonValueKind.Object || !answer.TryGetProperty("reply", out var reply))
            {
                throw new FormatException("Each of the \"answers\" needs a \"reply\".");
            }

            var when = answer.TryGetProperty("when", out var condition) ? ReadValues(condition, "when") : [];
            script._answers.Add((when, ReadValues(reply, "reply")));
        }

        return script;
    }

    // The first one whose "when" the message has. Null when there is none.
    public Dictionary<string, string>? FindReply(IReadOnlyDictionary<string, string> message)
    {
        return _answers.Find(answer => answer.When.All(value => message.TryGetValue(value.Key, out var text) && text == value.Value)).Reply;
    }

    private static Dictionary<string, string> ReadValues(JsonElement element, string name)
    {
        return MessageJson.Read(element) ?? throw new FormatException($"\"{name}\" has to be an object.");
    }
}
