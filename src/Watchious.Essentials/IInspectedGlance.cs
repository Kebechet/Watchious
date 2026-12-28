namespace Watchious.Essentials;

// What the watch faces, Tiles and Smart Stack show of the app, for the inspector. Watchious.Glance registers one for the complications and
// one for the cards.
internal interface IInspectedGlance
{
    // Gets each one from now on, as soon as the watch has it. Null for nobody.
    Action<InspectedGlance>? Listener { get; set; }

    // What the watch has now, also from an earlier run of the app.
    IReadOnlyList<InspectedGlance> Read();

    // Asks the app what all of them show, as at its start.
    Task UpdateAllAsync(CancellationToken cancellationToken);
}

// Types: a complication's (ComplicationType), or null for a card. Data: a JSON object as text (ComplicationData, GlanceCardData).
internal sealed record InspectedGlance(string Id, IReadOnlyList<string>? Types, string Data);
