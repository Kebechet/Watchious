namespace Watchious.Essentials;

// The watch of the preview and live mode, and its user, for the services that an app adds itself, such as Watchious.Health's. Nobody
// registers one on a real watch.
internal interface ISimulatedWatch
{
    bool IsAppleWatch { get; }

    TimeProvider Clock { get; }

    // The made-up strap of Watchious.Bluetooth.
    bool IsHeartRateStrapNear { get; }

    // Whether the app's project has WatchiousBackgroundRecording, for Watchious.Audio.
    bool CanRecordInBackground { get; }

    SimulatedUser ReadUser();

    // On a background thread, as a watch's sensors do, until it is disposed.
    IDisposable Every(TimeSpan interval, Action tick);

    // For what IPermissions doesn't ask for, such as "HeartRate". Null before the app asked.
    bool? IsAllowed(string permission);

    // Whether the watch showed the user a question, which it doesn't when it knows the answer.
    bool Ask(string permission);

    // A question with two answers in a dialog, as a screen of the watch's own.
    Task<bool> ConfirmAsync(string title, string message, string accept, string cancel);
}

// HeartRate in beats per minute, Distance in meters and Steps since the app started, Speed in meters per second. Location is null while
// the GPS finds none.
internal readonly record struct SimulatedUser(double HeartRate, double Distance, double Steps, double Speed, Location? Location)
{
    // In meters per second. A slower user walks.
    public const double SlowestRun = 7 / 3.6;
    // Faster than one runs, the user rides a bike.
    public const double SlowestRide = 20 / 3.6;
    public const double SlowestDrive = 35 / 3.6;
}
