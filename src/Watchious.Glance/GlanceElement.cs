using Watchious.Controls;

namespace Watchious.Glance;

/// <summary>What may have an icon outside the app's pages: a complication, a card, a card's row and a card's button.</summary>
public abstract record GlanceElement
{
    private protected GlanceElement()
    {
    }

    /// <summary>An icon that both watches have.</summary>
    public Icon? Icon { get; init; }

    /// <summary>An SF Symbol for the Apple Watch, in place of the Icon.</summary>
    public string? AppleSymbol { get; init; }

    /// <summary>A Material icon for Wear OS, in place of the Icon.</summary>
    /// <remarks>
    /// A release build keeps only the icons whose names it finds in the code, as in <c>MaterialIcon = "DirectionsWalk"</c>. The project
    /// names the others: <c>&lt;WatchiousMaterialIcon Include="DirectionsWalk" /&gt;</c>.
    /// </remarks>
    public string? MaterialIcon { get; init; }

    /// <summary>One of the app's images, in place of an icon. Only its shape is shown, in a color of the watch.</summary>
    public string? Image { get; init; }

    internal bool HasIcon => Icon is not null || AppleSymbol is not null || MaterialIcon is not null || Image is not null;
}
