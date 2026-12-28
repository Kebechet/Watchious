namespace Watchious.Essentials;

// Watchious's own texts that a user sees or hears. An app gives its own, by the names below, with UseWatchiousTexts<T>() (README,
// "Localization"). Each is looked up when it is needed, as the watch's language can change while the app runs.
internal sealed class WatchiousTexts(Func<string, string?>? find = null)
{
    public string Error => FindError() ?? "Something went wrong";

    public string Back => FindBack() ?? "Back";

    public string Retry => Find("Retry") ?? "Retry";

    public string OK => Find("OK") ?? "OK";

    public string Cancel => Find("Cancel") ?? "Cancel";

    // Kinds of notification, as the settings of a Wear OS watch list them: the app's without a channel of its own, and those of
    // IHealthService's workouts, of IRuntimeSession, and of IGeolocation and IAudioRecorder in the background.
    public string Notifications => Find("Notifications") ?? "Notifications";

    public string Workout => Find("Workout") ?? "Workout";

    public string Session => Find("Session") ?? "Session";

    public string Alarm => Find("Alarm") ?? "Alarm";

    public string Location => Find("Location") ?? "Location";

    public string Recording => Find("Recording") ?? "Recording";

    // The notification of a running workout on Wear OS.
    public string WorkoutInProgress => Find("WorkoutInProgress") ?? "Workout in progress";

    // The button that ends a ringing alarm on Wear OS.
    public string StopAlarm => Find("StopAlarm") ?? "Stop";

    // The hosts have the English ones of these themselves, for an app that couldn't start.
    public string? FindBack()
    {
        return Find("Back");
    }

    public string? FindError()
    {
        return Find("Error");
    }

    public string? FindDismiss()
    {
        return Find("Dismiss");
    }

    private string? Find(string name)
    {
        return find?.Invoke($"Watchious.{name}");
    }
}
