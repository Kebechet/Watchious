namespace Watchious.Bluetooth;

/// <summary>
/// The heart rate of a connected strap, or of another device with Bluetooth's standard Heart Rate Service. A strap follows a quick change,
/// such as in intervals, better than a watch at the wrist.
/// </summary>
/// <remarks>
/// <code>
/// device = await Bluetooth.ConnectAsync(found.Id);
/// strap = new HeartRateStrap(device);
/// strap.HeartRateChanged += OnHeartRate;
/// await strap.StartAsync();
/// </code>
/// Dispose ends the reading, and the connection stays the device's own.
/// </remarks>
/// <param name="device">The connected device.</param>
public sealed class HeartRateStrap(IBluetoothDevice device) : IDisposable
{
    private static readonly Guid Measurement = BluetoothUuid.Create(0x2A37);

    private readonly Lock _lock = new();
    private bool _isListening;

    /// <summary>The Heart Rate Service, for IBluetooth.StartScanAsync.</summary>
    public static Guid Service { get; } = BluetoothUuid.Create(0x180D);

    /// <summary>
    /// A new measurement, about once a second. Raised on any thread. Subscribers unsubscribe when they are disposed.
    /// </summary>
    public event EventHandler<HeartRateMeasurement>? HeartRateChanged;

    /// <summary>Turns HeartRateChanged on.</summary>
    /// <param name="cancellationToken">Ends the waiting.</param>
    /// <returns>A task that ends once the strap has agreed.</returns>
    /// <exception cref="ArgumentException">The device has no Heart Rate Service.</exception>
    /// <exception cref="IOException">The strap refused, or the connection is gone.</exception>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            if (!_isListening)
            {
                _isListening = true;
                device.ValueChanged += OnValue;
            }
        }

        try
        {
            await device.SubscribeAsync(Service, Measurement, cancellationToken);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Turns HeartRateChanged off.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            if (!_isListening)
            {
                return;
            }

            _isListening = false;
            device.ValueChanged -= OnValue;
        }
    }

    private void OnValue(object? sender, BluetoothValue value)
    {
        if (value.Service != Service || value.Characteristic != Measurement)
        {
            return;
        }

        var measurement = HeartRateMeasurement.Read(value.Value);
        if (measurement is not null)
        {
            HeartRateChanged?.Invoke(this, measurement);
        }
    }
}
