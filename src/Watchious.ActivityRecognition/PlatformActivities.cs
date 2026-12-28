namespace Watchious.ActivityRecognition;

// What the two watches answer, as one activity.
internal static class PlatformActivities
{
    // Google's DetectedActivity: https://developers.google.com/android/reference/com/google/android/gms/location/DetectedActivity
    private const int GoogleInVehicle = 0;
    private const int GoogleOnBicycle = 1;
    private const int GoogleOnFoot = 2;
    private const int GoogleStill = 3;
    private const int GoogleTilting = 5;
    private const int GoogleWalking = 7;
    private const int GoogleRunning = 8;

    // The bits of watchOS/ActivityRecognition.swift.
    private const int AppleStationary = 1;
    private const int AppleWalking = 2;
    private const int AppleRunning = 4;
    private const int AppleAutomotive = 8;
    private const int AppleCycling = 16;

    // Google tells each activity it thinks of with its probability in percent, the most probable one first. Null when the watch was only
    // turned, which says nothing about its user.
    public static RecognizedActivity? FromGoogle(IReadOnlyList<(int Type, int Percent)> activities, DateTimeOffset time)
    {
        if (activities.Count == 0 || activities[0].Type == GoogleTilting)
        {
            return null;
        }

        var (type, percent) = activities[0];
        var activity = type switch
        {
            GoogleInVehicle => UserActivity.InVehicle,
            GoogleOnBicycle => UserActivity.Cycling,
            GoogleStill => UserActivity.Still,
            // Walking and running are kinds of it, and come beside it with a probability of their own.
            GoogleOnFoot => FindPercent(activities, GoogleRunning) > FindPercent(activities, GoogleWalking) ? UserActivity.Running : UserActivity.Walking,
            GoogleWalking => UserActivity.Walking,
            GoogleRunning => UserActivity.Running,
            _ => UserActivity.Unknown,
        };
        var confidence = percent switch
        {
            >= 75 => ActivityConfidence.High,
            >= 50 => ActivityConfidence.Medium,
            _ => ActivityConfidence.Low,
        };
        return new RecognizedActivity(activity, confidence, time);
    }

    // Apple tells several at once, such as automotive and stationary in a car at a red light, and none while the user moves in a way that
    // it doesn't know.
    public static RecognizedActivity FromApple(int bits, int confidence, double secondsSince1970)
    {
        var activity = bits switch
        {
            _ when (bits & AppleAutomotive) != 0 => UserActivity.InVehicle,
            _ when (bits & AppleCycling) != 0 => UserActivity.Cycling,
            _ when (bits & AppleRunning) != 0 => UserActivity.Running,
            _ when (bits & AppleWalking) != 0 => UserActivity.Walking,
            _ when (bits & AppleStationary) != 0 => UserActivity.Still,
            _ => UserActivity.Unknown,
        };
        return new RecognizedActivity(activity, (ActivityConfidence)confidence, DateTimeOffset.UnixEpoch.AddSeconds(secondsSince1970));
    }

    private static int FindPercent(IReadOnlyList<(int Type, int Percent)> activities, int type)
    {
        return activities.FirstOrDefault(activity => activity.Type == type).Percent;
    }
}
