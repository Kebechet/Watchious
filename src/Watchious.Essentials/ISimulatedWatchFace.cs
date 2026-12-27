namespace Watchious.Essentials;

// The watch faces beside the preview's watch, for Watchious.Glance. Nobody registers one on a real watch.
internal interface ISimulatedWatchFace
{
    // A complication's types (ComplicationType) and what it shows, a JSON object as text (ComplicationData).
    void Show(string complicationId, IReadOnlyList<string> types, string data);
}
