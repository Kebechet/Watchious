namespace Watchious.Glance;

/// <summary>What one of the app's complications shows (WatchiousAppBuilder.AddComplication).</summary>
/// <remarks>
/// It runs in the app, never in the watch face: when the app calls IComplications.UpdateAsync, and when the app starts and the
/// complication has nothing yet, or something in another language or from another version of the app. A Debug build asks at every
/// start. The watch keeps what it returned until the next time.
/// </remarks>
public interface IComplicationProvider
{
    /// <summary>What the complication shows now, and from which moments on something else.</summary>
    /// <remarks>
    /// <code>
    /// public async Task&lt;IReadOnlyList&lt;ComplicationEntry&gt;&gt; GetEntriesAsync(CancellationToken cancellationToken)
    /// {
    ///     var steps = await journal.CountTodayAsync(cancellationToken);
    ///     return
    ///     [
    ///         new ComplicationEntry($"{steps:N0}") { Icon = Icon.Walk },
    ///         new ComplicationEntry("0") { Icon = Icon.Walk, Start = DateTime.Today.AddDays(1) },
    ///     ];
    /// }
    /// </code>
    /// </remarks>
    /// <param name="cancellationToken">Cancelled when nobody waits for them any more.</param>
    /// <returns>The entries, in any order. None for a complication that has nothing to show.</returns>
    Task<IReadOnlyList<ComplicationEntry>> GetEntriesAsync(CancellationToken cancellationToken);
}
