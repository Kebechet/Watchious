namespace Watchious.Glance;

/// <summary>The app's cards: the Tiles of Wear OS, and those in the Smart Stack of an Apple Watch.</summary>
/// <remarks>
/// The app calls it when what they show has changed, also in an IBackgroundTask or an IPushHandler:
/// <code>
/// await journal.AddAsync(workout);
/// await cards.UpdateAsync("workouts");
/// </code>
/// </remarks>
public interface IGlanceCards
{
    /// <summary>Asks a card's provider what it shows, and gives it to the watch.</summary>
    /// <param name="id">The card's id, as in AddGlanceCard.</param>
    /// <param name="cancellationToken">Stops the provider.</param>
    /// <returns>A task that ends when the watch has it. The card shows it a moment later.</returns>
    /// <exception cref="ArgumentException">The app has no card with this id.</exception>
    Task UpdateAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Does the same for all of the app's cards.</summary>
    /// <param name="cancellationToken">Stops the providers.</param>
    /// <returns>A task that ends when the watch has them.</returns>
    Task UpdateAllAsync(CancellationToken cancellationToken = default);
}
