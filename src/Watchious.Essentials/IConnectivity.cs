namespace Watchious.Essentials;

public interface IConnectivity
{
    // ⚠️ Always Internet on watchOS, which doesn't tell an app whether it is online. A request without a network throws an
    // HttpRequestException there.
    NetworkAccess NetworkAccess { get; }
}

public enum NetworkAccess
{
    Unknown,
    None,
    Internet,
}
