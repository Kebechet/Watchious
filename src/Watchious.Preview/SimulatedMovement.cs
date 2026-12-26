using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Preview;

// How the watch's user moves at a moment: metres, metres per second, steps per minute, and heartbeats per minute.
internal readonly record struct Movement(
    TimeSpan Time, double Distance, double Speed, double Steps, double Cadence, double HeartRate, RoutePosition Position)
{
    public const double SlowestRun = 7 / 3.6;
    // Faster than one runs, the user rides a bike.
    public const double SlowestRide = 20 / 3.6;

    public bool IsOnFoot => Speed is > 0 and < SlowestRide;

    public bool IsRunning => Speed is >= SlowestRun and < SlowestRide;

    // accuracy in metres.
    public Location ToLocation(DateTimeOffset time, double accuracy)
    {
        var point = Position.Point;
        return new Location(point.Latitude, point.Longitude, time)
        {
            Altitude = point.Altitude,
            Accuracy = accuracy,
            VerticalAccuracy = accuracy,
            Speed = Speed,
            Course = Speed == 0 ? null : Position.Course,
        };
    }
}

// The user of the simulated watch, who follows a route at the speed picked on the page. Everything that a watch measures of it comes from
// here, so that the positions, the steps and the sensors tell of the same walk.
internal sealed class SimulatedMovement : IDisposable
{
    private const double RestingHeartRate = 62;
    // How fast the heart follows the speed: two thirds of the way in this time.
    private static readonly TimeSpan HeartRateTime = TimeSpan.FromSeconds(20);

    private readonly PreviewWatch _watch;
    private readonly ILogger _logger;
    private readonly TimeProvider _clock;
    private readonly long _start;
    private readonly Lock _lock = new();
    private TimeSpan _time;
    private double _distance;
    private double _steps;
    private double _speed;
    private double _heartRate = RestingHeartRate;
    private PreviewRoute _route;
    private double _routeStart;

    public SimulatedMovement(PreviewWatch watch, ILogger logger, TimeProvider clock)
    {
        _watch = watch;
        _logger = logger;
        _clock = clock;
        _start = clock.GetTimestamp();
        _speed = watch.Settings.Speed / 3.6;
        _route = watch.Routes.Load(watch.Settings.Route, logger);
        watch.SettingsChanged += OnSettingsChanged;
    }

    public Movement Read()
    {
        lock (_lock)
        {
            Advance();
            return new Movement(_time, _distance, _speed, _steps, FindCadence(_speed), ReadHeartRate(), _route.At(_distance - _routeStart));
        }
    }

    public void Dispose()
    {
        _watch.SettingsChanged -= OnSettingsChanged;
    }

    private void OnSettingsChanged(PreviewSettings previous)
    {
        lock (_lock)
        {
            Advance();
            _speed = _watch.Settings.Speed / 3.6;
            if (previous.Route != _watch.Settings.Route)
            {
                _route = _watch.Routes.Load(_watch.Settings.Route, _logger);
                _routeStart = _distance;
            }
        }
    }

    // With the speed since the last time.
    private void Advance()
    {
        var time = _clock.GetElapsedTime(_start);
        var passed = time - _time;
        _time = time;
        _distance += passed.TotalSeconds * _speed;
        _steps += passed.TotalMinutes * FindCadence(_speed);
        var target = FindHeartRate(_speed);
        _heartRate = target + (_heartRate - target) * Math.Exp(-passed / HeartRateTime);
    }

    // Goes up and down a little, as a real one, unless the page sets it.
    private double ReadHeartRate()
    {
        var picked = _watch.Settings.HeartRate;
        return picked > 0
            ? picked
            : Math.Round(_heartRate + 3 * Math.Sin(Math.Tau * _time.TotalSeconds / 17) + Math.Sin(Math.Tau * _time.TotalSeconds / 5));
    }

    private static double FindCadence(double speed)
    {
        return speed switch
        {
            0 or >= Movement.SlowestRide => 0,
            < Movement.SlowestRun => 60 + 36 * speed,
            _ => 145 + 7.2 * speed,
        };
    }

    // About 100 for a walk, 150 for a run of 10 km/h and 160 for a ride of 30 km/h.
    private static double FindHeartRate(double speed)
    {
        return speed switch
        {
            0 => RestingHeartRate,
            < Movement.SlowestRun => 70 + 22 * speed,
            < Movement.SlowestRide => 100 + 18 * speed,
            _ => 60 + 12 * speed,
        };
    }
}
