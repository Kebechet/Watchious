namespace Watchious.Essentials;

// The watch faces, Tiles, Smart Stack and Control Center beside the preview's watch, for Watchious.Glance. Nobody registers one on a real watch.
internal interface ISimulatedWatchFace
{
    // A complication's types (ComplicationType) and what it shows, a JSON object as text (ComplicationData).
    void ShowComplication(string id, IReadOnlyList<string> types, string data);

    // What a card shows, in the same way (GlanceCardData).
    void ShowCard(string id, string data);

    // Whether a toggle of the Control Center is on, in the same way (ControlToggleData).
    void ShowToggle(string id, string data);

    // A tap on a toggle calls set with its id and what the user wants.
    void ListenToToggles(Func<string, bool, Task> set);
}
