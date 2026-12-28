namespace Watchious.Bluetooth;

/// <summary>A connected device. Its values are in characteristics, which belong to its services.</summary>
/// <remarks>
/// <code>
/// var value = await device.ReadAsync(BluetoothUuid.Create(0x180F), BluetoothUuid.Create(0x2A19));
/// </code>
/// ⚠️ With the wrist down, or behind the watch face, the connection lasts only while a workout or a runtime session keeps the app running.
/// </remarks>
public interface IBluetoothDevice : IDisposable
{
    /// <summary>Its id on this watch, for the next IBluetooth.ConnectAsync.</summary>
    string Id { get; }

    /// <summary>What it calls itself. Null when it doesn't say.</summary>
    string? Name { get; }

    /// <summary>False once the connection is gone. The app connects again with IBluetooth.ConnectAsync, which gives a new device.</summary>
    bool IsConnected { get; }

    /// <summary>All that it can tell and be told.</summary>
    IReadOnlyList<BluetoothCharacteristic> Characteristics { get; }

    /// <summary>
    /// How many bytes one WriteAsync without a response takes, which the watch and the device agree on. With a response it is always 512.
    /// </summary>
    int LongestWriteWithoutResponse { get; }

    /// <summary>Asks for a value.</summary>
    /// <param name="service">The service that the characteristic belongs to.</param>
    /// <param name="characteristic">What to read.</param>
    /// <param name="cancellationToken">Ends the waiting.</param>
    /// <returns>The value, in the device's own format.</returns>
    /// <exception cref="ArgumentException">The device doesn't have it, or doesn't let it be read.</exception>
    /// <exception cref="IOException">The device refused, or the connection is gone.</exception>
    Task<byte[]> ReadAsync(Guid service, Guid characteristic, CancellationToken cancellationToken = default);

    /// <summary>Sends a value to the device, and waits until it has it.</summary>
    /// <param name="service">The service that the characteristic belongs to.</param>
    /// <param name="characteristic">What to write.</param>
    /// <param name="value">The value, in the device's own format.</param>
    /// <param name="withResponse">
    /// Whether the device says that it has it. False is faster, and nothing tells when a value gets lost. A characteristic that has only
    /// one of the two always takes that one.
    /// </param>
    /// <param name="cancellationToken">Ends the waiting.</param>
    /// <returns>A task that ends once the value is sent.</returns>
    /// <exception cref="ArgumentException">
    /// The device doesn't have it, or doesn't let it be written, or the value is too long for one write.
    /// </exception>
    /// <exception cref="IOException">The device refused, or the connection is gone.</exception>
    Task WriteAsync(Guid service, Guid characteristic, byte[] value, bool withResponse = true, CancellationToken cancellationToken = default);

    /// <summary>Has the device tell each new value of a characteristic, which ValueChanged raises.</summary>
    /// <param name="service">The service that the characteristic belongs to.</param>
    /// <param name="characteristic">What to listen to.</param>
    /// <param name="cancellationToken">Ends the waiting.</param>
    /// <returns>A task that ends once the device has agreed.</returns>
    /// <exception cref="ArgumentException">The device doesn't have it, or doesn't tell its changes.</exception>
    /// <exception cref="IOException">The device refused, or the connection is gone.</exception>
    Task SubscribeAsync(Guid service, Guid characteristic, CancellationToken cancellationToken = default);

    /// <summary>Ends what SubscribeAsync began. Ending the connection does it too.</summary>
    /// <param name="service">The service that the characteristic belongs to.</param>
    /// <param name="characteristic">What not to listen to any more.</param>
    /// <param name="cancellationToken">Ends the waiting.</param>
    /// <returns>A task that ends once the device has agreed.</returns>
    /// <exception cref="ArgumentException">The device doesn't have it, or doesn't tell its changes.</exception>
    /// <exception cref="IOException">The device refused, or the connection is gone.</exception>
    Task UnsubscribeAsync(Guid service, Guid characteristic, CancellationToken cancellationToken = default);

    /// <summary>
    /// A new value that the app has subscribed to. Raised on any thread, one after the other. Subscribers unsubscribe when they are
    /// disposed.
    /// </summary>
    event EventHandler<BluetoothValue>? ValueChanged;

    /// <summary>
    /// The connection is gone, for example because the device is too far away. Not raised by Dispose. Raised on any thread. Subscribers
    /// unsubscribe when they are disposed.
    /// </summary>
    event EventHandler? Disconnected;
}

/// <summary>Something that a device tells or can be told.</summary>
/// <param name="Service">The service that it belongs to.</param>
/// <param name="Id">What it is, such as 2A19 for the charge of a battery.</param>
/// <param name="Operations">What an app can do with it.</param>
public sealed record BluetoothCharacteristic(Guid Service, Guid Id, BluetoothOperations Operations);

/// <summary>What an app can do with a characteristic.</summary>
[Flags]
public enum BluetoothOperations
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>IBluetoothDevice.ReadAsync.</summary>
    Read = 1,

    /// <summary>IBluetoothDevice.WriteAsync.</summary>
    Write = 2,

    /// <summary>IBluetoothDevice.WriteAsync without a response.</summary>
    WriteWithoutResponse = 4,

    /// <summary>IBluetoothDevice.SubscribeAsync.</summary>
    Subscribe = 8,
}

/// <summary>A new value of a characteristic.</summary>
/// <param name="Service">The service that the characteristic belongs to.</param>
/// <param name="Characteristic">What the value is of.</param>
/// <param name="Value">The value, in the device's own format.</param>
public sealed record BluetoothValue(Guid Service, Guid Characteristic, byte[] Value);
