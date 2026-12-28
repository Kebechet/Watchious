using System.Buffers.Binary;
using Watchious.Essentials;

namespace Watchious.Bluetooth;

// What the preview and live mode have near their watch: a heart rate strap that sends the simulated user's heart rate.
internal sealed class SimulatedBluetooth(ISimulatedWatch watch) : IBluetoothBackend
{
    private const string StrapId = "simulated-heart-rate-strap";
    private const string StrapName = "Heart rate strap";
    private const int SignalStrength = -55;

    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    private IDisposable? _scan;

    public bool IsSupported => true;

    public bool NeedsLocation => false;

    public Task<bool> IsOnAsync()
    {
        return Task.FromResult(true);
    }

    public void StartScan(IReadOnlyCollection<Guid> services, Action<FoundBluetoothDevice> found)
    {
        if (services.Count > 0 && !services.Contains(HeartRateStrap.Service))
        {
            return;
        }

        _scan = watch.Every(Interval, () =>
        {
            if (watch.IsHeartRateStrapNear)
            {
                found(new FoundBluetoothDevice(StrapId, StrapName, SignalStrength, [HeartRateStrap.Service]));
            }
        });
    }

    public void StopScan()
    {
        _scan?.Dispose();
        _scan = null;
    }

    public async Task<IBluetoothLink> ConnectAsync(string id, IBluetoothListener listener, CancellationToken cancellationToken)
    {
        if (id != StrapId)
        {
            throw new IOException("The watch doesn't know this Bluetooth device.");
        }

        var near = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var looking = watch.Every(Interval, () =>
        {
            if (watch.IsHeartRateStrapNear)
            {
                near.TrySetResult();
            }
        });
        await near.Task.WaitAsync(cancellationToken);
        return new Strap(watch, listener);
    }

    private sealed class Strap : IBluetoothLink
    {
        private const int Chest = 1;
        private const int Charge = 80;
        // A one-byte heart rate, contact with the skin, and the times between the beats: HeartRateMeasurement.
        private const byte Flags = 0b10110;

        private static readonly Guid Measurement = BluetoothUuid.Create(0x2A37);
        private static readonly Guid Place = BluetoothUuid.Create(0x2A38);
        private static readonly Guid Battery = BluetoothUuid.Create(0x180F);
        private static readonly Guid BatteryLevel = BluetoothUuid.Create(0x2A19);

        private readonly ISimulatedWatch _watch;
        private readonly IBluetoothListener _listener;
        private readonly IDisposable _beating;
        private volatile bool _isSubscribed;

        public Strap(ISimulatedWatch watch, IBluetoothListener listener)
        {
            _watch = watch;
            _listener = listener;
            _beating = watch.Every(Interval, Beat);
        }

        public string? Name => StrapName;

        public IReadOnlyList<BluetoothCharacteristic> Characteristics { get; } =
        [
            new(HeartRateStrap.Service, Measurement, BluetoothOperations.Subscribe),
            new(HeartRateStrap.Service, Place, BluetoothOperations.Read),
            new(Battery, BatteryLevel, BluetoothOperations.Read),
        ];

        public int LongestWriteWithoutResponse => 20;

        public Task<byte[]> ReadAsync(Guid service, Guid characteristic)
        {
            return Task.FromResult<byte[]>([characteristic == Place ? (byte)Chest : (byte)Charge]);
        }

        public Task WriteAsync(Guid service, Guid characteristic, byte[] value, bool withResponse)
        {
            throw new NotSupportedException();
        }

        public Task SetSubscribedAsync(Guid service, Guid characteristic, bool isSubscribed)
        {
            _isSubscribed = isSubscribed;
            return Task.CompletedTask;
        }

        public void Disconnect()
        {
            _beating.Dispose();
        }

        private void Beat()
        {
            if (!_watch.IsHeartRateStrapNear)
            {
                Disconnect();
                _listener.OnDisconnected();
                return;
            }

            if (!_isSubscribed)
            {
                return;
            }

            var rate = (byte)Math.Clamp(Math.Round(_watch.ReadUser().HeartRate), 30, 220);
            byte[] value = [Flags, rate, 0, 0];
            BinaryPrimitives.WriteUInt16LittleEndian(value.AsSpan(2), (ushort)(60 * 1024 / rate));
            _listener.OnValue(new BluetoothValue(HeartRateStrap.Service, Measurement, value));
        }
    }
}
