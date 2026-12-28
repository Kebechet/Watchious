using System.Text.Json.Nodes;

namespace Watchious.AppIntents;

// What the watch, or the preview's page, gets about an intent that has run.
internal sealed record AppIntentAnswer(string? Dialog = null, string? Route = null, string? Error = null, bool IsCancelled = false)
{
    // For AppIntents.swift.
    public string ToJson()
    {
        var json = new JsonObject();
        AddUnlessNull("dialog", Dialog);
        AddUnlessNull("route", Route);
        AddUnlessNull("error", Error);
        if (IsCancelled)
        {
            json["isCancelled"] = true;
        }

        return json.ToJsonString();

        void AddUnlessNull(string name, string? value)
        {
            if (value is not null)
            {
                json[name] = value;
            }
        }
    }
}
