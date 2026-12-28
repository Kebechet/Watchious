namespace Watchious.AppIntents;

/// <summary>The Action button of an Apple Watch Ultra while a workout of the app runs.</summary>
/// <remarks>
/// The first press starts a workout when the user chose the app in Settings &gt; Action Button. The app is in that list with a
/// &lt;WatchiousAppIntent ActionButton="StartWorkout"&gt; in its project. Watches without the button do nothing here.
/// </remarks>
public interface IActionButton
{
    /// <summary>Says what a press does from now on, such as ending a lap.</summary>
    /// <remarks>
    /// Call it as soon as the workout has started, from the button or on a page of the app. The last one counts. It runs without opening the
    /// app, unless it has OpensApp="true". When the watch refuses it, the app's log says why.
    /// </remarks>
    /// <param name="appIntentId">One of the app's intents (WatchiousAppBuilder.AddAppIntent).</param>
    /// <param name="cancellationToken">Stops waiting for the watch.</param>
    /// <returns>A task that ends when the watch knows it.</returns>
    /// <exception cref="ArgumentException">The app has no such intent.</exception>
    /// <exception cref="InvalidOperationException">None of the app's intents starts a workout for the button.</exception>
    Task SetNextActionAsync(string appIntentId, CancellationToken cancellationToken = default);
}
