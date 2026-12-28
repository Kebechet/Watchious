namespace Watchious.AppIntents;

// Who runs the app's intents: watchOS, or the page of the preview.
internal interface IAppIntentSystem
{
    // The function runs an intent by its id. It never throws.
    void Start(Func<string, CancellationToken, Task<AppIntentAnswer>> perform);
}
