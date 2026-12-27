namespace Watchious.Essentials;

// The watch of the preview and live mode, and its user, for the services that an app adds itself, such as Watchious.Health's. Nobody
// registers one on a real watch.
internal interface ISimulatedWatch
{
    bool IsAppleWatch { get; }

    TimeProvider Clock { get; }

    SimulatedUser ReadUser();

    // On a background thread, as a watch's sensors do, until it is disposed.
    IDisposable Every(TimeSpan interval, Action tick);

    // For what IPermissions doesn't ask for, such as "HeartRate". Null before the app asked.
    bool? IsAllowed(string permission);

    // Whether the watch showed the user a question, which it doesn't when it knows the answer.
    bool Ask(string permission);
}

// HeartRate in beats per minute, Distance in meters and Steps since the app started, Speed in meters per second. Location is null while
// the GPS finds none.
internal readonly record struct SimulatedUser(double HeartRate, double Distance, double Steps, double Speed, Location? Location);
