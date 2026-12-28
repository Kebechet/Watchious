namespace Watchious.Glance;

/// <summary>The app's complications on the watch faces and, on the Apple Watch, in the Smart Stack.</summary>
/// <remarks>
/// The app calls it when what they show has changed, also in an IBackgroundTask or an IPushHandler:
/// <code>
/// await journal.AddAsync(steps);
/// await complications.UpdateAsync("steps");
/// </code>
/// </remarks>
public interface IComplications
{
    /// <summary>Asks a complication's provider for its entries, and gives them to the watch.</summary>
    /// <param name="id">The complication's id, as in AddComplication.</param>
    /// <param name="cancellationToken">Stops the provider.</param>
    /// <returns>A task that ends when the watch has them. The watch face shows them a moment later.</returns>
    /// <exception cref="ArgumentException">The app has no complication with this id.</exception>
    Task UpdateAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Does the same for all of the app's complications.</summary>
    /// <param name="cancellationToken">Stops the providers.</param>
    /// <returns>A task that ends when the watch has them.</returns>
    Task UpdateAllAsync(CancellationToken cancellationToken = default);
}
