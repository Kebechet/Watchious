using Microsoft.Extensions.Logging;

namespace Watchious.Preview;

// How the watch's user moves at a moment: metres, metres per second, and steps per minute.
internal readonly record struct Movement(TimeSpan Time, double Distance, double Speed, double Steps, double Cadence, RoutePosition Position)
{
    public const double SlowestRun = 7 / 3.6;
    // Faster than one runs, the user rides a bike.
    public const double SlowestRide = 20 / 3.6;

    public bool IsOnFoot => Speed is > 0 and < SlowestRide;

    public bool IsRunning => Speed is >= SlowestRun and < SlowestRide;
}

// The user of the simulated watch, who follows a route at the speed picked on the page. Everything that a watch measures of it comes from
// here, so that the positions, the steps and the sensors tell of the same walk.
internal sealed class SimulatedMovement : IDisposable
{
    private readonly PreviewWatch _watch;
    private readonly ILogger _logger;
    private readonly TimeProvider _clock;
    private readonly long _start;
    private readonly Lock _lock = new();
    private TimeSpan _time;
    private double _distance;
    private double _steps;
    private double _speed;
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
            return new Movement(_time, _distance, _speed, _steps, FindCadence(_speed), _route.At(_distance - _routeStart));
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
}
