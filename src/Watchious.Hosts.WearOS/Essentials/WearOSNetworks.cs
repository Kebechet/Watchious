using Android.App;
using Android.Content;
using Android.Net;

[assembly: UsesPermission(Android.Manifest.Permission.ChangeNetworkState)]

namespace Watchious.Hosts.WearOS.Essentials;

// Networks other than the one Wear OS has picked, as
// https://developer.android.com/training/wearables/data/network-access describes. A watch near its phone is online through it
// over Bluetooth, which is slow, with Wi-Fi off. Android binds a whole process to a network, so other requests of the app use
// it too meanwhile.
internal static class WearOSNetworks
{
    private const long LargeSize = 5_000_000;
    private const int WifiTimeoutMilliseconds = 30_000;

    private static readonly Lock Lock = new();
    private static int _bindings;

    // Null when the size isn't worth it, the watch isn't on Bluetooth, or there is no known Wi-Fi in reach.
    public static async Task<IDisposable?> UseWifiForAsync(Context context, long size, CancellationToken cancellationToken)
    {
        var manager = GetManager(context);
        if (size < LargeSize || !IsOnBluetooth(manager))
        {
            return null;
        }

        var callback = new WifiCallback();
        using var builder = new NetworkRequest.Builder();
        builder.AddTransportType(TransportType.Wifi);
        manager.RequestNetwork(builder.Build()!, callback, WifiTimeoutMilliseconds);
        try
        {
            var network = await callback.Result.WaitAsync(cancellationToken);
            if (network is not null)
            {
                return Bind(manager, network, () => manager.UnregisterNetworkCallback(callback));
            }
        }
        catch (System.OperationCanceledException)
        {
            manager.UnregisterNetworkCallback(callback);
            throw;
        }

        return null;
    }

    // A job has to use the network it was given, which needn't be the active one.
    public static IDisposable? UseUnlessActive(Context context, Network? network)
    {
        var manager = GetManager(context);
        return network is null || network.Equals(manager.ActiveNetwork) ? null : Bind(manager, network, () => { });
    }

    private static ConnectivityManager GetManager(Context context)
    {
        return (ConnectivityManager)context.GetSystemService(Context.ConnectivityService)!;
    }

    private static bool IsOnBluetooth(ConnectivityManager manager)
    {
        return manager.GetNetworkCapabilities(manager.ActiveNetwork)?.HasTransport(TransportType.Bluetooth) ?? false;
    }

    private static Binding Bind(ConnectivityManager manager, Network network, Action release)
    {
        lock (Lock)
        {
            _bindings++;
            manager.BindProcessToNetwork(network);
        }

        return new Binding(() =>
        {
            lock (Lock)
            {
                _bindings--;
                if (_bindings == 0)
                {
                    manager.BindProcessToNetwork(null);
                }
            }

            release();
        });
    }

    private sealed class Binding(Action release) : IDisposable
    {
        private Action? _release = release;

        public void Dispose()
        {
            Interlocked.Exchange(ref _release, null)?.Invoke();
        }
    }

    private sealed class WifiCallback : ConnectivityManager.NetworkCallback
    {
        private readonly TaskCompletionSource<Network?> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<Network?> Result => _result.Task;

        public override void OnAvailable(Network network)
        {
            _result.TrySetResult(network);
        }

        // After the timeout. Android has let the request go by itself.
        public override void OnUnavailable()
        {
            _result.TrySetResult(null);
        }
    }
}
