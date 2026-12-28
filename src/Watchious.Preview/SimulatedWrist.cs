using System.Numerics;
using Watchious.Essentials;

namespace Watchious.Preview;

// What the sensors of a watch measure on a wrist that swings with the steps. Its axes are those of IAccelerometer; in the world x points
// east, y north and z up.
internal static class SimulatedWrist
{
    private const float ToRadians = MathF.PI / 180;
    // Between two orientations, for the speed of the turn.
    private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(5);
    // In microteslas, about that of Central Europe: to the north and into the ground.
    private static readonly Vector3 MagneticField = new(0, 20, -44);

    public static Quaternion Orientation(Movement movement)
    {
        var (swing, _) = Strength(movement);
        // A step is half of the arm's way there and back. Without steps the arm still sways a little.
        var phase = movement.IsOnFoot ? Math.PI * movement.Steps : Math.Tau * movement.Time.TotalSeconds / 6;
        var pitch = swing * (float)Math.Sin(phase);
        var roll = swing / 3 * (float)Math.Cos(phase);
        return Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -(float)movement.Position.Course * ToRadians)
            * Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitch * ToRadians)
            * Quaternion.CreateFromAxisAngle(Vector3.UnitY, roll * ToRadians);
    }

    // In g, with the ground's push of each step.
    public static Vector3 Acceleration(Movement movement)
    {
        var motion = Motion(movement);
        return motion.Gravity + motion.UserAcceleration;
    }

    public static DeviceMotionData Motion(Movement movement)
    {
        var (_, push) = Strength(movement);
        var phase = movement.IsOnFoot ? Math.Tau * movement.Steps : Math.Tau * movement.Time.TotalSeconds * 7;
        return new DeviceMotionData(
            ToWatch(Vector3.UnitZ, movement),
            ToWatch(push * (float)Math.Cos(phase) * Vector3.UnitZ, movement));
    }

    // In radians per second. Without the turns of the route, whose corners take no time.
    public static Vector3 AngularVelocity(Movement movement)
    {
        var later = movement with { Time = movement.Time + Moment, Steps = movement.Steps + movement.Cadence * Moment.TotalMinutes };
        var turn = Quaternion.Conjugate(Orientation(movement)) * Orientation(later);
        return 2 * new Vector3(turn.X, turn.Y, turn.Z) / (float)Moment.TotalSeconds;
    }

    public static Vector3 Magnetism(Movement movement)
    {
        return ToWatch(MagneticField, movement);
    }

    // In hectopascals: the standard atmosphere's at that height, with a little weather.
    public static double Pressure(Movement movement)
    {
        var weather = 0.3 * Math.Sin(Math.Tau * movement.Time.TotalMinutes / 10);
        return 1013.25 * Math.Pow(1 - 2.25577e-5 * movement.Position.Point.Altitude, 5.25588) + weather;
    }

    private static Vector3 ToWatch(Vector3 vector, Movement movement)
    {
        return Vector3.Transform(vector, Quaternion.Conjugate(Orientation(movement)));
    }

    // How far the arm swings to each side, in degrees, and how hard the ground pushes, in g.
    private static (float Swing, float Push) Strength(Movement movement)
    {
        if (movement.Speed == 0)
        {
            return (1, 0.005f);
        }

        if (!movement.IsOnFoot)
        {
            return (3, 0.08f);
        }

        return movement.IsRunning ? (35, 1) : (25, 0.25f);
    }
}
