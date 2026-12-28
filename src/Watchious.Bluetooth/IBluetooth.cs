namespace Watchious.Bluetooth;

/// <summary>
/// Finds Bluetooth LE devices near the watch, such as a heart rate strap or a power meter, and connects to them: Core Bluetooth on
/// watchOS and Android's Bluetooth on Wear OS. The watch is always the one that connects.
/// </summary>
/// <remarks>
/// <code>
/// Bluetooth.DeviceFound += OnDeviceFound;
/// await Bluetooth.StartScanAsync([HeartRateStrap.Service]);
/// </code>
/// </remarks>
public interface IBluetooth
{
    /// <summary>Whether this watch has Bluetooth LE. The watch simulator has none.</summary>
    bool IsSupported { get; }

    /// <summary>Whether it looks for devices: from StartScanAsync until StopScan.</summary>
    bool IsScanning { get; }

    /// <summary>Looks for devices near the watch, which DeviceFound tells.</summary>
    /// <remarks>
    /// Asks for the permission on first use. The app says why it needs it in its project:
    /// <code>
    /// &lt;WatchiousUsageDescription Include="Bluetooth" Text="Reads your heart rate strap." /&gt;
    /// </code>
    /// ⚠️ It costs battery, so stop it once the device is found.
    /// </remarks>
    /// <param name="services">
    /// Only devices that say they have one of these services, such as HeartRateStrap.Service. Without any it finds every device nearby,
    /// and only while the screen is on.
    /// </param>
    /// <returns>A task that ends once the user has allowed it and the watch looks.</returns>
    /// <exception cref="Essentials.PermissionException">The user doesn't allow it.</exception>
    /// <exception cref="Essentials.FeatureNotEnabledException">Bluetooth is turned off.</exception>
    /// <exception cref="Essentials.FeatureNotSupportedException">IsSupported is false.</exception>
    /// <exception cref="InvalidOperationException">It is already looking.</exception>
    Task StartScanAsync(IReadOnlyCollection<Guid>? services = null);

    /// <summary>Ends the search, as a page does in its Dispose. Connected devices stay connected.</summary>
    void StopScan();

    /// <summary>
    /// A device near the watch: once for each, and again when the watch learns its name or more of its services. Raised on any thread.
    /// Subscribers unsubscribe when they are disposed.
    /// </summary>
    event EventHandler<FoundBluetoothDevice>? DeviceFound;

    /// <summary>
    /// Connects to a device that DeviceFound told, or that the app remembers by its id. It waits until the device is near, so an app that
    /// doesn't want to wait forever cancels it.
    /// </summary>
    /// <remarks>
    /// <code>
    /// using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(30));
    /// strap = await Bluetooth.ConnectAsync(found.Id, patience.Token);
    /// </code>
    /// ⚠️ An Apple Watch lets each app connect to two devices at the same time.
    /// </remarks>
    /// <param name="id">The device's id on this watch.</param>
    /// <param name="cancellationToken">Ends the waiting.</param>
    /// <returns>The connected device. Dispose it to end the connection.</returns>
    /// <exception cref="Essentials.PermissionException">The user doesn't allow it.</exception>
    /// <exception cref="Essentials.FeatureNotEnabledException">Bluetooth is turned off.</exception>
    /// <exception cref="Essentials.FeatureNotSupportedException">IsSupported is false.</exception>
    /// <exception cref="InvalidOperationException">The app is connected to it already, or waits for it.</exception>
    /// <exception cref="IOException">The watch doesn't know the device any more, or it doesn't answer as it should.</exception>
    Task<IBluetoothDevice> ConnectAsync(string id, CancellationToken cancellationToken = default);
}

/// <summary>A device that the watch has found.</summary>
/// <param name="Id">
/// Its id on this watch, which the app can keep for the next time. ⚠️ Another watch or phone has another one for the same device.
/// </param>
/// <param name="Name">What it calls itself. Null when it doesn't say.</param>
/// <param name="SignalStrength">How strongly the watch receives it, in dBm: about -40 beside the watch and -90 far away.</param>
/// <param name="Services">The services that it says it has. A connected device often has more.</param>
public sealed record FoundBluetoothDevice(string Id, string? Name, int SignalStrength, IReadOnlyList<Guid> Services);
