using Watchious.Essentials;

namespace Watchious.Maps;

/// <summary>MAUI Essentials' Placemark: a place with its address in parts.</summary>
/// <remarks>A part that the watch doesn't know, or that the place doesn't have, is null.</remarks>
public sealed record Placemark
{
    /// <summary>Where the place is.</summary>
    public Location? Location { get; init; }

    /// <summary>The country's two letters, such as US.</summary>
    public string? CountryCode { get; init; }

    /// <summary>The country, in the language of the watch.</summary>
    public string? CountryName { get; init; }

    /// <summary>The name of the place, such as Golden Gate Bridge, or else its street and number or only the number.</summary>
    public string? FeatureName { get; init; }

    /// <summary>The postal code.</summary>
    public string? PostalCode { get; init; }

    /// <summary>The part of the town.</summary>
    public string? SubLocality { get; init; }

    /// <summary>The street.</summary>
    public string? Thoroughfare { get; init; }

    /// <summary>The number in the street.</summary>
    public string? SubThoroughfare { get; init; }

    /// <summary>The town.</summary>
    public string? Locality { get; init; }

    /// <summary>The state or region, such as CA.</summary>
    public string? AdminArea { get; init; }

    /// <summary>The county or district.</summary>
    public string? SubAdminArea { get; init; }

    // For the watch's search. Empty when no part is known.
    internal string ToSearch()
    {
        string?[] lines = [Join(Thoroughfare, SubThoroughfare), Join(PostalCode, Locality), AdminArea, CountryName ?? CountryCode];
        var address = string.Join(", ", lines.Where(line => !string.IsNullOrWhiteSpace(line)));
        return address.Length > 0 ? address : FeatureName?.Trim() ?? "";
    }

    private static string Join(params string?[] parts)
    {
        return string.Join(' ', parts.Where(part => !string.IsNullOrWhiteSpace(part)));
    }
}
