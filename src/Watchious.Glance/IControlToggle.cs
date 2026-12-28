namespace Watchious.Glance;

/// <summary>One of the app's toggles in the Control Center of an Apple Watch (WatchiousAppBuilder.AddControlToggle).</summary>
/// <remarks>
/// It runs in the app, which the watch starts for a tap on the toggle when it is closed. The watch keeps the last answer and shows it without
/// the app:
/// <code>
/// public sealed class SilentToggle(Settings settings) : IControlToggle
/// {
///     public Task&lt;bool&gt; GetIsOnAsync(CancellationToken cancellationToken)
///     {
///         return Task.FromResult(settings.IsSilent);
///     }
///
///     public Task SetIsOnAsync(bool isOn, CancellationToken cancellationToken)
///     {
///         settings.IsSilent = isOn;
///         return Task.CompletedTask;
///     }
/// }
/// </code>
/// Nobody asks it on Wear OS, which has no place for an app's controls.
/// </remarks>
public interface IControlToggle
{
    /// <summary>Whether it is on now: when the app starts for the first time, after a tap, and when the app calls IControlToggles.UpdateAsync.</summary>
    /// <param name="cancellationToken">Cancelled when nobody waits for it any more.</param>
    /// <returns>True for on.</returns>
    Task<bool> GetIsOnAsync(CancellationToken cancellationToken);

    /// <summary>The user tapped it. The watch has shown the new state already, and asks GetIsOnAsync after it whether that is true.</summary>
    /// <param name="isOn">What the user wants.</param>
    /// <param name="cancellationToken">Cancelled when the app ends.</param>
    /// <returns>A task that ends when the app has done it.</returns>
    Task SetIsOnAsync(bool isOn, CancellationToken cancellationToken);
}
