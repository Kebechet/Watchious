using System.Text.Json;

namespace Watchious.Garmin;

// A row of the watch's menu. One without an id only shows something. IsOn is null for one that is no switch.
internal sealed record GarminRow(string Text, string? Detail = null, string? Id = null, bool? IsOn = null);

// What a row, or the back button, does: an event of one of the app's elements, or a list of a picker's items that opens.
internal sealed record GarminAction(ulong EventHandlerId, string EventName, string? Value = null, uint? PickerToOpen = null)
{
    public static GarminAction OpenPicker(uint nodeId)
    {
        return new GarminAction(0, "", PickerToOpen: nodeId);
    }
}

// What the watch shows. Key is another one for another page, dialog or list of a picker's items, for which the watch starts at the
// top again. Without CanGoBack the back button ends the watch's app.
internal sealed record GarminScreen(
    string Key,
    string? Title,
    bool CanGoBack,
    IReadOnlyList<GarminRow> Rows,
    IReadOnlyDictionary<string, GarminAction> Actions)
{
    public static GarminScreen Empty { get; } = new("", null, false, [], new Dictionary<string, GarminAction>());

    public byte[] ToJson(int version)
    {
        var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteNumber("version", version);
            json.WriteString("key", Key);
            if (Title is not null)
            {
                json.WriteString("title", Title);
            }

            json.WriteBoolean("back", CanGoBack);
            json.WriteStartArray("rows");
            foreach (var row in Rows)
            {
                Write(json, row);
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return buffer.ToArray();
    }

    public bool ShowsTheSameAs(GarminScreen other)
    {
        return Key == other.Key && Title == other.Title && CanGoBack == other.CanGoBack && Rows.SequenceEqual(other.Rows);
    }

    // Only what a row has, as Bluetooth is slow.
    private static void Write(Utf8JsonWriter json, GarminRow row)
    {
        json.WriteStartObject();
        json.WriteString("text", row.Text);
        if (row.Detail is not null)
        {
            json.WriteString("detail", row.Detail);
        }

        if (row.Id is not null)
        {
            json.WriteString("id", row.Id);
        }

        if (row.IsOn is not null)
        {
            json.WriteBoolean("on", row.IsOn.Value);
        }

        json.WriteEndObject();
    }
}
