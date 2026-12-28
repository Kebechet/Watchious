using System.Text.Json;
using System.Text.Json.Serialization;

namespace Watchious.Bluetooth;

// The JSON of watchOS/Bluetooth.swift.
internal static class AppleBluetoothMessages
{
    public static AppleBluetoothEvent ReadEvent(string json)
    {
        return JsonSerializer.Deserialize(json, AppleBluetoothJsonContext.Default.AppleBluetoothEvent)!;
    }

    public static AppleBluetoothConnection ReadConnection(string json)
    {
        return JsonSerializer.Deserialize(json, AppleBluetoothJsonContext.Default.AppleBluetoothConnection)!;
    }
}

// Found and Value are what it is of the two. A connection that is gone has neither.
internal sealed record AppleBluetoothEvent(
    string Device, string? Name, int? Signal, Guid[]? Services, Guid? Service, Guid? Characteristic, byte[]? Value)
{
    [JsonIgnore]
    public FoundBluetoothDevice? Found => Signal is null ? null : new FoundBluetoothDevice(Device, Name, Signal.Value, Services ?? []);

    [JsonIgnore]
    public BluetoothValue? NewValue => Value is null ? null : new BluetoothValue(Service ?? Guid.Empty, Characteristic ?? Guid.Empty, Value);
}

internal sealed record AppleBluetoothConnection(string? Name, int LongestWrite, AppleBluetoothCharacteristic[] Characteristics);

internal sealed record AppleBluetoothCharacteristic(Guid Service, Guid Id, int Properties);

[JsonSerializable(typeof(AppleBluetoothEvent))]
[JsonSerializable(typeof(AppleBluetoothConnection))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
internal sealed partial class AppleBluetoothJsonContext : JsonSerializerContext;
