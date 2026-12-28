namespace Watchious.Bluetooth;

/// <summary>The ids of standard services and characteristics, which Bluetooth's documents name by four digits.</summary>
public static class BluetoothUuid
{
    /// <summary>
    /// The whole id for the four digits of a standard one, such as 0x180D for the service of a heart rate strap. They are in
    /// https://www.bluetooth.com/specifications/assigned-numbers/.
    /// </summary>
    /// <param name="number">The four digits.</param>
    /// <returns>The id, as the other methods of this package take it.</returns>
    public static Guid Create(ushort number)
    {
        return new Guid(number, 0x0000, 0x1000, 0x80, 0x00, 0x00, 0x80, 0x5F, 0x9B, 0x34, 0xFB);
    }
}
