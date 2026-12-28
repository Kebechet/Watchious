using Watchious.Essentials;

namespace Watchious.Bluetooth;

internal sealed class BluetoothDevice(string id, WatchEvents events, Action<BluetoothDevice> ended) : IBluetoothDevice, IBluetoothListener
{
    // The longest value that Bluetooth has.
    private const int LongestValue = 512;

    // Android runs only one operation of a connection at a time, and refuses another one meanwhile.
    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly TaskCompletionSource _gone = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock _lock = new();
    private IBluetoothLink? _link;
    private bool _isGone;

    public event EventHandler<BluetoothValue>? ValueChanged;

    public event EventHandler? Disconnected;

    public string Id => id;

    public string? Name => _link?.Name;

    public bool IsConnected => _link is not null && !_isGone;

    public IReadOnlyList<BluetoothCharacteristic> Characteristics => _link?.Characteristics ?? [];

    public int LongestWriteWithoutResponse => Math.Min(_link?.LongestWriteWithoutResponse ?? 0, LongestValue);

    // Once, when the device is connected. The connection may be gone again already.
    public void Begin(IBluetoothLink link)
    {
        lock (_lock)
        {
            _link = _isGone ? null : link;
        }

        if (_link is null)
        {
            throw CreateGoneError();
        }
    }

    public async Task<byte[]> ReadAsync(Guid service, Guid characteristic, CancellationToken cancellationToken = default)
    {
        Find(service, characteristic, BluetoothOperations.Read, "be read");
        byte[] value = [];
        await RunAsync(async link => value = await link.ReadAsync(service, characteristic), cancellationToken);
        return value;
    }

    public Task WriteAsync(Guid service, Guid characteristic, byte[] value, bool withResponse = true, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(value);
        var operations = Find(service, characteristic, BluetoothOperations.Write | BluetoothOperations.WriteWithoutResponse, "be written");
        var responds = withResponse
            ? operations.HasFlag(BluetoothOperations.Write)
            : !operations.HasFlag(BluetoothOperations.WriteWithoutResponse);
        var longest = responds ? LongestValue : LongestWriteWithoutResponse;
        if (value.Length > longest)
        {
            throw new ArgumentException($"One write takes at most {longest} bytes, not {value.Length}.", nameof(value));
        }

        return RunAsync(link => link.WriteAsync(service, characteristic, value, responds), cancellationToken);
    }

    public Task SubscribeAsync(Guid service, Guid characteristic, CancellationToken cancellationToken = default)
    {
        return SetSubscribedAsync(service, characteristic, isSubscribed: true, cancellationToken);
    }

    public Task UnsubscribeAsync(Guid service, Guid characteristic, CancellationToken cancellationToken = default)
    {
        return SetSubscribedAsync(service, characteristic, isSubscribed: false, cancellationToken);
    }

    public void Dispose()
    {
        if (End())
        {
            _link?.Disconnect();
        }
    }

    void IBluetoothListener.OnValue(BluetoothValue value)
    {
        if (!_isGone)
        {
            events.Raise(ValueChanged, this, value);
        }
    }

    void IBluetoothListener.OnDisconnected()
    {
        if (End())
        {
            events.Raise(Disconnected, this);
        }
    }

    private static IOException CreateGoneError()
    {
        return new IOException("The connection to the Bluetooth device is gone.");
    }

    private Task SetSubscribedAsync(Guid service, Guid characteristic, bool isSubscribed, CancellationToken cancellationToken)
    {
        Find(service, characteristic, BluetoothOperations.Subscribe, "be subscribed to");
        return RunAsync(link => link.SetSubscribedAsync(service, characteristic, isSubscribed), cancellationToken);
    }

    private BluetoothOperations Find(Guid service, Guid characteristic, BluetoothOperations needed, string use)
    {
        var found = Characteristics.FirstOrDefault(other => other.Service == service && other.Id == characteristic)
            ?? throw new ArgumentException($"The Bluetooth device has no characteristic {characteristic} in a service {service}.", nameof(characteristic));
        return (found.Operations & needed) != 0
            ? found.Operations
            : throw new ArgumentException($"The Bluetooth device's characteristic {characteristic} can't {use}.", nameof(characteristic));
    }

    private async Task RunAsync(Func<IBluetoothLink, Task> operation, CancellationToken cancellationToken)
    {
        var turn = _turn.WaitAsync(cancellationToken);
        await Task.WhenAny(turn, _gone.Task);
        if (_isGone)
        {
            throw CreateGoneError();
        }

        await turn;
        var running = StartAsync(operation);
        await Task.WhenAny(running, _gone.Task).WaitAsync(cancellationToken);
        if (!running.IsCompleted)
        {
            throw CreateGoneError();
        }

        await running;
    }

    // It has its turn until the device has answered, also when the caller doesn't wait any more.
    private async Task StartAsync(Func<IBluetoothLink, Task> operation)
    {
        try
        {
            await operation(_link!);
        }
        finally
        {
            _turn.Release();
        }
    }

    // False when it had ended before.
    private bool End()
    {
        lock (_lock)
        {
            if (_isGone)
            {
                return false;
            }

            _isGone = true;
        }

        _gone.TrySetResult();
        ended(this);
        return true;
    }
}
