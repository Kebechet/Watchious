using Watchious.Essentials;

namespace Watchious.Preview;

// What an Apple Watch's pedometer makes of the simulated user's way, from here on.
internal sealed class SimulatedWalk(SimulatedMovement movement)
{
    private const double MetersPerFloor = 3;

    private readonly long _firstStep = (long)movement.Read().Steps;
    private Movement _latest = movement.Read();
    private TimeSpan _time;
    private double _distance;
    private double _ascent;
    private double _descent;

    public PedometerData Read()
    {
        var now = movement.Read();
        if (now.IsOnFoot)
        {
            _time += now.Time - _latest.Time;
            _distance += now.Distance - _latest.Distance;
            var climb = now.Position.Point.Altitude - _latest.Position.Point.Altitude;
            _ascent += Math.Max(climb, 0);
            _descent += Math.Max(-climb, 0);
        }

        _latest = now;
        return new PedometerData((long)now.Steps - _firstStep)
        {
            Distance = _distance,
            FloorsAscended = (int)(_ascent / MetersPerFloor),
            FloorsDescended = (int)(_descent / MetersPerFloor),
            Cadence = now.Cadence,
            Speed = now.IsOnFoot ? now.Speed : 0,
            AverageSpeed = _time > TimeSpan.Zero ? _distance / _time.TotalSeconds : 0,
        };
    }
}
