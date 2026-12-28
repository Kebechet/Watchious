namespace Watchious.Bluetooth;

// What each platform implements under BluetoothService and BluetoothDevice.
internal interface IBluetoothBackend
{
    bool IsSupported { get; }

    // Wear OS 3 finds devices only for an app that may know the location.
    bool NeedsLocation { get; }

    // Once the user has allowed it.
    Task<bool> IsOnAsync();

    // The devices come on any thread, also the same one again and again.
    void StartScan(IReadOnlyCollection<Guid> services, Action<FoundBluetoothDevice> found);

    void StopScan();

    // Waits until the device is near. IOException for one that the watch doesn't know or that doesn't answer.
    Task<IBluetoothLink> ConnectAsync(string id, IBluetoothListener listener, CancellationToken cancellationToken);
}

// What a connected device tells by itself, on any thread.
internal interface IBluetoothListener
{
    void OnValue(BluetoothValue value);

    void OnDisconnected();
}

// A connected device. BluetoothDevice calls one operation at a time, and only what the characteristic can do. They throw an IOException,
// and none needs to end after the connection is gone.
internal interface IBluetoothLink
{
    string? Name { get; }

    IReadOnlyList<BluetoothCharacteristic> Characteristics { get; }

    int LongestWriteWithoutResponse { get; }

    Task<byte[]> ReadAsync(Guid service, Guid characteristic);

    Task WriteAsync(Guid service, Guid characteristic, byte[] value, bool withResponse);

    Task SetSubscribedAsync(Guid service, Guid characteristic, bool isSubscribed);

    // Tells the listener nothing more.
    void Disconnect();
}
