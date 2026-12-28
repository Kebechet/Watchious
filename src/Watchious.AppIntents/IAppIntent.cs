namespace Watchious.AppIntents;

/// <summary>
/// Something that Siri and the Shortcuts app of an Apple Watch do with the app, such as starting a run
/// (WatchiousAppBuilder.AddAppIntent).
/// </summary>
/// <remarks>
/// It runs in the app, which the watch starts for it when it is closed. One that doesn't open the app runs without a screen, and has 30
/// seconds. Wear OS has nothing of the kind, so nobody runs it there.
/// </remarks>
public interface IAppIntent
{
    /// <summary>Does it.</summary>
    /// <remarks>
    /// <code>
    /// public async Task&lt;AppIntentResult&gt; PerformAsync(CancellationToken cancellationToken)
    /// {
    ///     var glasses = await water.AddGlassAsync(cancellationToken);
    ///     return new AppIntentResult($"That makes {glasses} glasses today.");
    /// }
    /// </code>
    /// </remarks>
    /// <param name="cancellationToken">Cancelled when nobody waits for it any more.</param>
    /// <returns>What Siri says about it.</returns>
    /// <exception cref="AppIntentException">It can't be done. The user gets the message.</exception>
    Task<AppIntentResult> PerformAsync(CancellationToken cancellationToken);
}
