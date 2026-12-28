namespace Watchious.Controls.Maps;

/// <summary>MAUI's MapType: what a Map shows. On an Apple Watch the system may show the streets instead of the pictures.</summary>
public enum MapType
{
    /// <summary>Streets, paths and names.</summary>
    Street,

    /// <summary>Pictures from above.</summary>
    Satellite,

    /// <summary>Pictures from above, with streets and names.</summary>
    Hybrid,
}
