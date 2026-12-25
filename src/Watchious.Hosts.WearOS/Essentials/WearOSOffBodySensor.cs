using Android.Content;
using Android.Hardware;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

internal sealed class WearOSOffBodySensor : IOffBodySensor, IDisposable
{
    private readonly WearOSSensor<OffBodyData> _sensor;
    private readonly WatchEvents _events;

    public WearOSOffBodySensor(Context context, WatchEvents events)
    {
        _events = events;
        _sensor = new(context, SensorType.LowLatencyOffbodyDetect, "off-body sensor", Read, OnReading);
    }

    public event EventHandler<OffBodyChangedEventArgs>? ReadingChanged;

    public bool IsSupported => _sensor.IsSupported;

    public bool IsMonitoring => _sensor.IsMonitoring;

    public void Start()
    {
        _sensor.Start(SensorSpeed.Default);
    }

    public void Stop()
    {
        _sensor.Stop();
    }

    public void Dispose()
    {
        _sensor.Dispose();
    }

    // 1 on the wrist, 0 off it.
    private static OffBodyData Read(IList<float> values)
    {
        return new OffBodyData(values[0] != 0);
    }

    private void OnReading(OffBodyData data)
    {
        _events.Raise(ReadingChanged, this, new OffBodyChangedEventArgs(data));
    }
}
