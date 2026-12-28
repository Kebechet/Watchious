using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace Watchious.Bluetooth;

// Core Bluetooth through the SwiftUI host (watchOS/Bluetooth.swift).
internal sealed partial class CoreBluetoothBackend : IBluetoothBackend
{
    // The registered instance, which the native callbacks (static by nature) reach. The service is a singleton.
    private static CoreBluetoothBackend? _current;

    private readonly ILogger _logger;
    private readonly ConcurrentDictionary<long, TaskCompletionSource<string>> _pending = new();
    private readonly ConcurrentDictionary<string, IBluetoothListener> _listeners = new(StringComparer.OrdinalIgnoreCase);
    private volatile Action<FoundBluetoothDevice>? _found;
    private long _lastToken;

    public unsafe CoreBluetoothBackend(ILogger logger)
    {
        _logger = logger;
        _current = this;
        SetCallbacks(&OnAnswer, &OnEvent);
    }

    public bool IsSupported => ReadIsSupported() != 0;

    public bool NeedsLocation => false;

    public async Task<bool> IsOnAsync()
    {
        var answer = await AskAsync(ReadIsOn);
        return answer == "1";
    }

    public void StartScan(IReadOnlyCollection<Guid> services, Action<FoundBluetoothDevice> found)
    {
        _found = found;
        StartSearch(string.Join(' ', services));
    }

    public void StopScan()
    {
        _found = null;
        StopSearch();
    }

    public async Task<IBluetoothLink> ConnectAsync(string id, IBluetoothListener listener, CancellationToken cancellationToken)
    {
        _listeners[id] = listener;
        try
        {
            var answer = await AskAsync(token => Connect(id, token)).WaitAsync(cancellationToken);
            return new Link(this, id, AppleBluetoothMessages.ReadConnection(answer));
        }
        catch
        {
            Disconnect(id);
            throw;
        }
    }

    private void Disconnect(string id)
    {
        _listeners.TryRemove(id, out _);
        EndConnection(id);
    }

    private Task<string> AskAsync(Action<long> ask)
    {
        var token = Interlocked.Increment(ref _lastToken);
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[token] = completion;
        ask(token);
        return completion.Task;
    }

    private void OnEvent(AppleBluetoothEvent message)
    {
        if (message.Found is not null)
        {
            _found?.Invoke(message.Found);
            return;
        }

        if (!_listeners.TryGetValue(message.Device, out var listener))
        {
            return;
        }

        if (message.NewValue is not null)
        {
            listener.OnValue(message.NewValue);
            return;
        }

        _listeners.TryRemove(message.Device, out _);
        listener.OnDisconnected();
    }

    // The native callbacks must not let exceptions escape into Swift.
    [UnmanagedCallersOnly]
    private static unsafe void OnAnswer(long token, byte* error, byte* answer)
    {
        if (_current is null || !_current._pending.TryRemove(token, out var completion))
        {
            return;
        }

        if (error is null)
        {
            completion.TrySetResult(Marshal.PtrToStringUTF8((nint)answer) ?? "");
        }
        else
        {
            completion.TrySetException(new IOException(Marshal.PtrToStringUTF8((nint)error)));
        }
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnEvent(byte* json)
    {
        try
        {
            _current?.OnEvent(AppleBluetoothMessages.ReadEvent(Marshal.PtrToStringUTF8((nint)json)!));
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A Core Bluetooth callback threw.");
        }
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_bluetooth_is_supported")]
    private static partial int ReadIsSupported();

    [LibraryImport("__Internal", EntryPoint = "watchious_bluetooth_set_callbacks")]
    private static unsafe partial void SetCallbacks(delegate* unmanaged<long, byte*, byte*, void> onAnswer, delegate* unmanaged<byte*, void> onEvent);

    [LibraryImport("__Internal", EntryPoint = "watchious_bluetooth_is_on")]
    private static partial void ReadIsOn(long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_bluetooth_start_scan", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void StartSearch(string services);

    [LibraryImport("__Internal", EntryPoint = "watchious_bluetooth_stop_scan")]
    private static partial void StopSearch();

    [LibraryImport("__Internal", EntryPoint = "watchious_bluetooth_connect", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void Connect(string device, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_bluetooth_disconnect", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void EndConnection(string device);

    [LibraryImport("__Internal", EntryPoint = "watchious_bluetooth_read", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void Read(string device, string service, string characteristic, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_bluetooth_write", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void Write(string device, string service, string characteristic, byte[] value, int length, int withResponse, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_bluetooth_set_subscribed", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void SetSubscribed(string device, string service, string characteristic, int isSubscribed, long token);

    private sealed class Link(CoreBluetoothBackend backend, string id, AppleBluetoothConnection connection) : IBluetoothLink
    {
        public string? Name => connection.Name;

        public IReadOnlyList<BluetoothCharacteristic> Characteristics { get; } =
        [
            .. connection.Characteristics.Select(characteristic =>
                new BluetoothCharacteristic(characteristic.Service, characteristic.Id, GattProperties.ToOperations(characteristic.Properties))),
        ];

        public int LongestWriteWithoutResponse => connection.LongestWrite;

        public async Task<byte[]> ReadAsync(Guid service, Guid characteristic)
        {
            var answer = await backend.AskAsync(token => Read(id, Write(service), Write(characteristic), token));
            return Convert.FromBase64String(answer);
        }

        public Task WriteAsync(Guid service, Guid characteristic, byte[] value, bool withResponse)
        {
            return backend.AskAsync(token =>
                CoreBluetoothBackend.Write(id, Write(service), Write(characteristic), value, value.Length, withResponse ? 1 : 0, token));
        }

        public Task SetSubscribedAsync(Guid service, Guid characteristic, bool isSubscribed)
        {
            return backend.AskAsync(token => SetSubscribed(id, Write(service), Write(characteristic), isSubscribed ? 1 : 0, token));
        }

        public void Disconnect()
        {
            backend.Disconnect(id);
        }

        // As Swift writes them.
        private static string Write(Guid value)
        {
            return value.ToString().ToUpperInvariant();
        }
    }
}
