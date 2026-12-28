namespace Watchious.Bluetooth;

// The bits by which a device says what its characteristic can do. Core Bluetooth and Android both pass them on as they are.
internal static class GattProperties
{
    private const int Read = 0x02;
    private const int WriteWithoutResponse = 0x04;
    private const int Write = 0x08;
    private const int Notify = 0x10;
    private const int Indicate = 0x20;

    public static BluetoothOperations ToOperations(int properties)
    {
        return Of(Read, BluetoothOperations.Read)
            | Of(WriteWithoutResponse, BluetoothOperations.WriteWithoutResponse)
            | Of(Write, BluetoothOperations.Write)
            | Of(Notify | Indicate, BluetoothOperations.Subscribe);

        BluetoothOperations Of(int bits, BluetoothOperations operation)
        {
            return (properties & bits) != 0 ? operation : BluetoothOperations.None;
        }
    }
}
