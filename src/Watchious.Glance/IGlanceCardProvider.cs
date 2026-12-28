namespace Watchious.Glance;

/// <summary>What one of the app's cards shows (WatchiousAppBuilder.AddGlanceCard).</summary>
/// <remarks>
/// It runs in the app: when the app calls IGlanceCards.UpdateAsync, and when the app starts and the card has nothing yet, or something in
/// another language or from another version of the app. A Debug build asks at every start. The watch keeps what it returned until the next
/// time.
/// </remarks>
public interface IGlanceCardProvider
{
    /// <summary>What the card shows now, and from which moments on something else.</summary>
    /// <remarks>
    /// <code>
    /// public async Task&lt;IReadOnlyList&lt;GlanceCard&gt;&gt; GetCardsAsync(CancellationToken cancellationToken)
    /// {
    ///     var workouts = await journal.GetLatestAsync(3, cancellationToken);
    ///     return [new GlanceCard("Workouts") { Rows = [.. workouts.Select(workout => new GlanceRow(workout.Name))] }];
    /// }
    /// </code>
    /// </remarks>
    /// <param name="cancellationToken">Cancelled when nobody waits for them any more.</param>
    /// <returns>The card for each moment, in any order. None for a card that has nothing to show.</returns>
    Task<IReadOnlyList<GlanceCard>> GetCardsAsync(CancellationToken cancellationToken);
}
