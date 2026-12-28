using Watchious.Essentials;

namespace Watchious.Bluetooth;

internal sealed class BluetoothService(IBluetoothBackend backend, IPermissions permissions, WatchEvents events) : IBluetooth, IDisposable
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, FoundBluetoothDevice> _found = [];
    private readonly Dictionary<string, BluetoothDevice> _devices = [];
    private object? _scan;

    public event EventHandler<FoundBluetoothDevice>? DeviceFound;

    public bool IsSupported => backend.IsSupported;

    public bool IsScanning => _scan is not null;

    public async Task StartScanAsync(IReadOnlyCollection<Guid>? services = null)
    {
        var scan = new object();
        lock (_lock)
        {
            if (_scan is not null)
            {
                throw new InvalidOperationException("The app is already looking for Bluetooth devices; call StopScan first.");
            }

            _scan = scan;
            _found.Clear();
        }

        try
        {
            await EnsureReadyAsync();
            lock (_lock)
            {
                // Not when the page was left while the user was being asked.
                if (_scan == scan)
                {
                    backend.StartScan(services ?? [], device => OnFound(scan, device));
                }
            }
        }
        catch
        {
            lock (_lock)
            {
                _scan = _scan == scan ? null : _scan;
            }

            throw;
        }
    }

    public void StopScan()
    {
        lock (_lock)
        {
            if (_scan is not null)
            {
                _scan = null;
                backend.StopScan();
            }
        }
    }

    public async Task<IBluetoothDevice> ConnectAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        var device = new BluetoothDevice(id, events, Forget);
        lock (_lock)
        {
            if (!_devices.TryAdd(id, device))
            {
                throw new InvalidOperationException("The app is connected to this Bluetooth device already, or waits for it.");
            }
        }

        try
        {
            await EnsureReadyAsync();
            cancellationToken.ThrowIfCancellationRequested();
            var link = await backend.ConnectAsync(id, device, cancellationToken);
            device.Begin(link);
            return device;
        }
        catch
        {
            Forget(device);
            throw;
        }
    }

    public void Dispose()
    {
        StopScan();
        BluetoothDevice[] devices;
        lock (_lock)
        {
            devices = [.. _devices.Values];
        }

        foreach (var device in devices)
        {
            device.Dispose();
        }
    }

    private async Task EnsureReadyAsync()
    {
        if (!IsSupported)
        {
            throw new FeatureNotSupportedException("This watch has no Bluetooth LE.");
        }

        await permissions.EnsureAllowedAsync<Permissions.Bluetooth>(
            "The user didn't allow the app to use Bluetooth. The user can allow it in the watch's settings.");
        if (backend.NeedsLocation)
        {
            await permissions.EnsureAllowedAsync<Permissions.LocationWhenInUse>(
                "The user didn't allow the app to know the location, without which Wear OS 3 finds no Bluetooth devices.");
        }

        var isOn = await backend.IsOnAsync();
        if (!isOn)
        {
            throw new FeatureNotEnabledException("Bluetooth is turned off in the watch's settings.");
        }
    }

    private void OnFound(object scan, FoundBluetoothDevice device)
    {
        lock (_lock)
        {
            if (_scan != scan)
            {
                return;
            }

            if (_found.TryGetValue(device.Id, out var known))
            {
                // A device tells its name and its services in more than one message.
                device = device with { Name = device.Name ?? known.Name, Services = [.. known.Services.Union(device.Services)] };
                if (device.Name == known.Name && device.Services.Count == known.Services.Count)
                {
                    return;
                }
            }

            _found[device.Id] = device;
        }

        events.Raise(DeviceFound, this, device);
    }

    private void Forget(BluetoothDevice device)
    {
        lock (_lock)
        {
            if (_devices.TryGetValue(device.Id, out var current) && current == device)
            {
                _devices.Remove(device.Id);
            }
        }
    }
}

// Where there is no Bluetooth, such as in a console app that uses the app's services.
internal sealed class UnavailableBluetooth : IBluetoothBackend
{
    public bool IsSupported => false;

    public bool NeedsLocation => false;

    public Task<bool> IsOnAsync()
    {
        return Task.FromResult(false);
    }

    public void StartScan(IReadOnlyCollection<Guid> services, Action<FoundBluetoothDevice> found)
    {
    }

    public void StopScan()
    {
    }

    public Task<IBluetoothLink> ConnectAsync(string id, IBluetoothListener listener, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }
}
