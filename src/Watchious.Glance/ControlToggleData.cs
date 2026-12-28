using System.Text.Json;

namespace Watchious.Glance;

// What the watch keeps of a toggle. The readers: ControlWidgets.swift and the preview's simulation.js.
internal sealed record ControlToggleData(string Stamp, bool IsOn)
{
    public string ToJson()
    {
        return JsonSerializer.Serialize(this, GlanceJsonContext.Default.ControlToggleData);
    }
}
