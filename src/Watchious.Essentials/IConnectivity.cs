namespace Watchious.Essentials;

/// <summary>MAUI Essentials' IConnectivity: whether the watch has a network connection.</summary>
public interface IConnectivity
{
    /// <summary>Whether the watch has a network connection.</summary>
    /// <remarks>
    /// ⚠️ Always Internet on watchOS, which doesn't tell an app whether it is online. A request without a network throws an
    /// HttpRequestException there.
    /// </remarks>
    NetworkAccess NetworkAccess { get; }
}

/// <summary>Whether the watch has a network connection.</summary>
public enum NetworkAccess
{
    /// <summary>The watch doesn't tell.</summary>
    Unknown,

    /// <summary>No connection.</summary>
    None,

    /// <summary>A connection to the internet, also through the phone.</summary>
    Internet,
}
