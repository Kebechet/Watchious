using Android.Bluetooth;
using Android.Content;
using Android.Runtime;
using Microsoft.Extensions.Logging;
using AndroidDevice = Android.Bluetooth.BluetoothDevice;

namespace Watchious.Bluetooth.WearOS;

// One connection to a device. Not disposed, as Android may still have something for it.
internal sealed class GattConnection : BluetoothGattCallback, IBluetoothLink
{
    // The longest that Android takes. Without asking for it a device sends at most 20 bytes at once.
    private const int LongestMessage = 517;
    private const int ShortestMessage = 23;
    // What Bluetooth itself needs of each message.
    private const int MessageHeader = 3;

    // Turns the messages of a characteristic on and off: Client Characteristic Configuration.
    private static readonly Java.Util.UUID Configuration = AndroidUuids.From(BluetoothUuid.Create(0x2902));

    private readonly Context _context;
    private readonly IBluetoothListener _listener;
    private readonly ILogger _logger;
    private readonly BluetoothPower _power;
    private readonly TaskCompletionSource<bool> _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock _lock = new();
    private BluetoothGatt? _gatt;
    private TaskCompletionSource<byte[]>? _answer;
    private int _longestMessage = ShortestMessage;
    private bool _isDiscovering;
    private bool _isOver;

    public GattConnection(Context context, IBluetoothListener listener, ILogger logger)
    {
        _context = context;
        _listener = listener;
        _logger = logger;
        _power = new BluetoothPower(context, isOn =>
        {
            if (!isOn)
            {
                OnGone();
            }
        });
    }

    public string? Name { get; private set; }

    public IReadOnlyList<BluetoothCharacteristic> Characteristics { get; private set; } = [];

    public int LongestWriteWithoutResponse => _longestMessage - MessageHeader;

    // False when the device didn't answer, which happens now and then with a device that is near too.
    public async Task<bool> TryConnectAsync(AndroidDevice device, CancellationToken cancellationToken)
    {
        _power.Watch();
        var isConnected = false;
        try
        {
            _gatt = device.ConnectGatt(_context, autoConnect: false, this, BluetoothTransports.Le);
            isConnected = await _connected.Task.WaitAsync(cancellationToken);
            Name = device.Name;
            return isConnected;
        }
        finally
        {
            if (!isConnected)
            {
                Disconnect();
            }
        }
    }

    public Task<byte[]> ReadAsync(Guid service, Guid characteristic)
    {
        return RunAsync(gatt => gatt.ReadCharacteristic(Find(gatt, service, characteristic)));
    }

    public Task WriteAsync(Guid service, Guid characteristic, byte[] value, bool withResponse)
    {
        var type = withResponse ? GattWriteType.Default : GattWriteType.NoResponse;
        return RunAsync(gatt =>
        {
            var found = Find(gatt, service, characteristic);
            if (OperatingSystem.IsAndroidVersionAtLeast(33))
            {
                return gatt.WriteCharacteristic(found, value, (int)type) == (int)CurrentBluetoothStatusCodes.Success;
            }

            found.WriteType = type;
            found.SetValue(value);
            return gatt.WriteCharacteristic(found);
        });
    }

    public Task SetSubscribedAsync(Guid service, Guid characteristic, bool isSubscribed)
    {
        var found = Find(_gatt!, service, characteristic);
        var configuration = found.GetDescriptor(Configuration);
        if (configuration is null)
        {
            _gatt!.SetCharacteristicNotification(found, isSubscribed);
            return Task.CompletedTask;
        }

        var value = !isSubscribed ? BluetoothGattDescriptor.DisableNotificationValue!
            : found.Properties.HasFlag(GattProperty.Notify) ? BluetoothGattDescriptor.EnableNotificationValue!
            : BluetoothGattDescriptor.EnableIndicationValue!;
        return RunAsync(gatt =>
        {
            gatt.SetCharacteristicNotification(found, isSubscribed);
            if (OperatingSystem.IsAndroidVersionAtLeast(33))
            {
                return gatt.WriteDescriptor(configuration, [.. value]) == (int)CurrentBluetoothStatusCodes.Success;
            }

            configuration.SetValue([.. value]);
            return gatt.WriteDescriptor(configuration);
        });
    }

    public void Disconnect()
    {
        if (End())
        {
            _gatt?.Disconnect();
            _gatt?.Close();
        }
    }

    public override void OnConnectionStateChange(BluetoothGatt? gatt, [GeneratedEnum] GattStatus status, [GeneratedEnum] ProfileState newState)
    {
        if (newState == ProfileState.Connected && status == GattStatus.Success)
        {
            if (!gatt!.RequestMtu(LongestMessage))
            {
                Discover(gatt);
            }
        }
        else if (newState == ProfileState.Disconnected)
        {
            _logger.LogDebug("A Bluetooth connection ended: {Status}.", status);
            OnGone();
        }
    }

    public override void OnMtuChanged(BluetoothGatt? gatt, int mtu, [GeneratedEnum] GattStatus status)
    {
        if (status == GattStatus.Success)
        {
            _longestMessage = mtu;
        }

        if (!_isDiscovering)
        {
            Discover(gatt!);
        }
    }

    public override void OnServicesDiscovered(BluetoothGatt? gatt, [GeneratedEnum] GattStatus status)
    {
        if (status != GattStatus.Success)
        {
            OnGone();
            return;
        }

        Characteristics =
        [
            .. from service in gatt!.Services ?? []
               from characteristic in service.Characteristics ?? []
               select new BluetoothCharacteristic(AndroidUuids.Read(service.Uuid!), AndroidUuids.Read(characteristic.Uuid!), GattProperties.ToOperations((int)characteristic.Properties)),
        ];
        _connected.TrySetResult(true);
    }

    // Android 13 calls the ones with the value, and older versions the others.
    public override void OnCharacteristicRead(BluetoothGatt gatt, BluetoothGattCharacteristic characteristic, byte[] value, [GeneratedEnum] GattStatus status)
    {
        Answer(status, value);
    }

    public override void OnCharacteristicChanged(BluetoothGatt gatt, BluetoothGattCharacteristic characteristic, byte[] value)
    {
        Tell(characteristic, value);
    }

#pragma warning disable CA1422, CS0672, CS0618
    public override void OnCharacteristicRead(BluetoothGatt? gatt, BluetoothGattCharacteristic? characteristic, [GeneratedEnum] GattStatus status)
    {
        Answer(status, characteristic?.GetValue() ?? []);
    }

    public override void OnCharacteristicChanged(BluetoothGatt? gatt, BluetoothGattCharacteristic? characteristic)
    {
        Tell(characteristic!, characteristic!.GetValue() ?? []);
    }
#pragma warning restore CA1422, CS0672, CS0618

    public override void OnCharacteristicWrite(BluetoothGatt? gatt, BluetoothGattCharacteristic? characteristic, [GeneratedEnum] GattStatus status)
    {
        Answer(status, []);
    }

    public override void OnDescriptorWrite(BluetoothGatt? gatt, BluetoothGattDescriptor? descriptor, [GeneratedEnum] GattStatus status)
    {
        Answer(status, []);
    }

    private static BluetoothGattCharacteristic Find(BluetoothGatt gatt, Guid service, Guid characteristic)
    {
        return gatt.GetService(AndroidUuids.From(service))?.GetCharacteristic(AndroidUuids.From(characteristic))
            ?? throw new IOException("The Bluetooth device has changed what it offers. Connect to it again.");
    }

    private void Discover(BluetoothGatt gatt)
    {
        _isDiscovering = true;
        if (!gatt.DiscoverServices())
        {
            OnGone();
        }
    }

    private void Tell(BluetoothGattCharacteristic characteristic, byte[] value)
    {
        _listener.OnValue(new BluetoothValue(AndroidUuids.Read(characteristic.Service!.Uuid!), AndroidUuids.Read(characteristic.Uuid!), value));
    }

    private Task<byte[]> RunAsync(Func<BluetoothGatt, bool> begin)
    {
        var answer = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        _answer = answer;
        return begin(_gatt!) ? answer.Task : throw new IOException("Wear OS didn't pass this on to the Bluetooth device.");
    }

    private void Answer(GattStatus status, byte[] value)
    {
        var answer = Interlocked.Exchange(ref _answer, null);
        if (status == GattStatus.Success)
        {
            answer?.TrySetResult(value);
        }
        else
        {
            answer?.TrySetException(new IOException($"The Bluetooth device refused it: {status}."));
        }
    }

    private void OnGone()
    {
        if (!End())
        {
            return;
        }

        _gatt?.Close();
        if (!_connected.TrySetResult(false))
        {
            _listener.OnDisconnected();
        }
    }

    // False when it was over before.
    private bool End()
    {
        lock (_lock)
        {
            if (_isOver)
            {
                return false;
            }

            _isOver = true;
        }

        _power.Unwatch();
        return true;
    }
}
