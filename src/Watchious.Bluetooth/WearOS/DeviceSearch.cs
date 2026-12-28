using Android.Bluetooth;
using Android.Bluetooth.LE;
using Android.Content;
using Android.OS;
using Microsoft.Extensions.Logging;
using AndroidDevice = Android.Bluetooth.BluetoothDevice;
using ScanMode = Android.Bluetooth.LE.ScanMode;

namespace Watchious.Bluetooth.WearOS;

// One search for devices. Not disposed, as Android may still have something for it.
internal sealed class DeviceSearch : ScanCallback
{
    private readonly BluetoothAdapter _adapter;
    private readonly List<ScanFilter> _filters;
    private readonly Action<AndroidDevice, FoundBluetoothDevice> _found;
    private readonly ILogger _logger;
    private readonly BluetoothPower _power;

    private DeviceSearch(
        Context context,
        BluetoothAdapter adapter,
        List<ScanFilter> filters,
        Action<AndroidDevice, FoundBluetoothDevice> found,
        ILogger logger)
    {
        _adapter = adapter;
        _filters = filters;
        _found = found;
        _logger = logger;
        _power = new BluetoothPower(context, isOn =>
        {
            if (isOn)
            {
                Begin();
            }
        });
    }

    // For devices with one of the services, or all devices without any. Those only while the screen is on, which is Android's own limit.
    public static DeviceSearch OfServices(
        Context context,
        BluetoothAdapter adapter,
        IReadOnlyCollection<Guid> services,
        Action<AndroidDevice, FoundBluetoothDevice> found,
        ILogger logger)
    {
        List<ScanFilter> filters = [.. services.Select(service => new ScanFilter.Builder().SetServiceUuid(new ParcelUuid(AndroidUuids.From(service)))!.Build()!)];
        return new DeviceSearch(context, adapter, filters, found, logger);
    }

    public static DeviceSearch OfDevice(
        Context context,
        BluetoothAdapter adapter,
        string address,
        Action<AndroidDevice, FoundBluetoothDevice> found,
        ILogger logger)
    {
        return new DeviceSearch(context, adapter, [new ScanFilter.Builder().SetDeviceAddress(address)!.Build()!], found, logger);
    }

    public void Start()
    {
        _power.Watch();
        Begin();
    }

    public void Stop()
    {
        _power.Unwatch();
        // Null while Bluetooth is off, which has ended the search.
        _adapter.BluetoothLeScanner?.StopScan(this);
    }

    public override void OnScanResult(ScanCallbackType callbackType, ScanResult? result)
    {
        var device = result?.Device;
        if (result is null || device is null)
        {
            return;
        }

        var record = result.ScanRecord;
        var name = string.IsNullOrEmpty(record?.DeviceName) ? null : record.DeviceName;
        var services = (record?.ServiceUuids ?? []).Select(service => AndroidUuids.Read(service.Uuid!));
        _found(device, new FoundBluetoothDevice(device.Address!, name, result.Rssi, [.. services]));
    }

    public override void OnScanFailed(ScanFailure errorCode)
    {
        _logger.LogWarning("Wear OS doesn't look for Bluetooth devices: {Error}.", errorCode);
    }

    private void Begin()
    {
        var settings = new ScanSettings.Builder().SetScanMode(ScanMode.LowLatency)!.Build();
        _adapter.BluetoothLeScanner?.StartScan(_filters, settings, this);
    }
}
