namespace Watchious.Glance;

/// <summary>The app's toggles in the Control Center of an Apple Watch.</summary>
/// <remarks>
/// The app calls it when it has changed what one of them stands for:
/// <code>
/// settings.IsSilent = true;
/// await toggles.UpdateAsync("silent");
/// </code>
/// </remarks>
public interface IControlToggles
{
    /// <summary>Asks a toggle's class whether it is on, and tells the watch.</summary>
    /// <param name="id">The toggle's id, as in AddControlToggle.</param>
    /// <param name="cancellationToken">Stops asking.</param>
    /// <returns>A task that ends when the watch has it. The toggle shows it a moment later.</returns>
    /// <exception cref="ArgumentException">The app has no toggle with this id.</exception>
    Task UpdateAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Does the same for all of the app's toggles.</summary>
    /// <param name="cancellationToken">Stops asking.</param>
    /// <returns>A task that ends when the watch has them.</returns>
    Task UpdateAllAsync(CancellationToken cancellationToken = default);
}
