using Android.Bluetooth;
using Android.Content;
using Android.Content.PM;
using Microsoft.Extensions.Logging;
using AndroidDevice = Android.Bluetooth.BluetoothDevice;
using Application = Android.App.Application;

namespace Watchious.Bluetooth.WearOS;

// Android's BluetoothLeScanner and BluetoothGatt.
internal sealed class AndroidBluetooth(ILogger logger) : IBluetoothBackend
{
    // Android lets an app begin only a few searches in half a minute, and tells nothing of what another one finds.
    private static readonly TimeSpan BetweenSearches = TimeSpan.FromSeconds(8);

    private readonly Context _context = Application.Context;
    private DeviceSearch? _search;

    public bool IsSupported => _context.PackageManager!.HasSystemFeature(PackageManager.FeatureBluetoothLe) && Adapter is not null;

    public bool NeedsLocation => !OperatingSystem.IsAndroidVersionAtLeast(31);

    private BluetoothAdapter? Adapter => (_context.GetSystemService(Context.BluetoothService) as BluetoothManager)?.Adapter;

    public Task<bool> IsOnAsync()
    {
        return Task.FromResult(Adapter?.IsEnabled ?? false);
    }

    public void StartScan(IReadOnlyCollection<Guid> services, Action<FoundBluetoothDevice> found)
    {
        _search = DeviceSearch.OfServices(_context, Adapter!, services, (_, device) => found(device), logger);
        _search.Start();
    }

    public void StopScan()
    {
        _search?.Stop();
        _search = null;
    }

    // Android's own waiting (autoConnect) doesn't find a device that Bluetooth hasn't seen since it was turned on, as it can't tell what
    // kind of address it has. A search tells it, and the connection that follows is quick.
    public async Task<IBluetoothLink> ConnectAsync(string id, IBluetoothListener listener, CancellationToken cancellationToken)
    {
        if (!BluetoothAdapter.CheckBluetoothAddress(id))
        {
            throw new IOException("The watch doesn't know this Bluetooth device.");
        }

        while (true)
        {
            var nextSearch = Task.Delay(BetweenSearches, cancellationToken);
            var device = await FindAsync(id, cancellationToken);
            var connection = new GattConnection(_context, listener, logger);
            var isConnected = await connection.TryConnectAsync(device, cancellationToken);
            if (isConnected)
            {
                return connection;
            }

            await nextSearch;
        }
    }

    private async Task<AndroidDevice> FindAsync(string id, CancellationToken cancellationToken)
    {
        var near = new TaskCompletionSource<AndroidDevice>(TaskCreationOptions.RunContinuationsAsynchronously);
        var search = DeviceSearch.OfDevice(_context, Adapter!, id, (device, _) => near.TrySetResult(device), logger);
        search.Start();
        try
        {
            return await near.Task.WaitAsync(cancellationToken);
        }
        finally
        {
            search.Stop();
        }
    }
}
