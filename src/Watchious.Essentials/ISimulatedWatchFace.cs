namespace Watchious.Essentials;

// The watch faces, Tiles and Smart Stack beside the preview's watch, for Watchious.Glance. Nobody registers one on a real watch.
internal interface ISimulatedWatchFace
{
    // A complication's types (ComplicationType) and what it shows, a JSON object as text (ComplicationData).
    void ShowComplication(string id, IReadOnlyList<string> types, string data);

    // What a card shows, in the same way (GlanceCardData).
    void ShowCard(string id, string data);
}
