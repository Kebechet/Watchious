using Microsoft.AspNetCore.Components;
using Watchious.Essentials;

namespace Watchious.Controls.Maps;

/// <summary>MAUI's Pin: marks a place on the Map that it is in.</summary>
public sealed class Pin : NativePart
{
    /// <summary>Where it is.</summary>
    [Parameter, EditorRequired]
    public Location Location { get; set; } = null!;

    /// <summary>The name of the place. The map shows it below the pin or after a tap, and a screen reader says it.</summary>
    [Parameter, EditorRequired]
    public string Label { get; set; } = "";

    /// <summary>The color of the pin. Null for the red one of the watch's own maps.</summary>
    [Parameter]
    public Color? Color { get; set; }

    /// <summary>Runs when the user taps the pin.</summary>
    [Parameter]
    public EventCallback MarkerClicked { get; set; }

    /// <inheritdoc />
    protected override string PartName => nameof(Pin);

    /// <inheritdoc />
    protected override void AddNativeAttributes(NativeViewAttributes attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        attributes.Add(nameof(Location), MapText.Of(Location ?? throw new InvalidOperationException($"The Pin \"{Label}\" has no Location.")));
        attributes.Add(nameof(Label), Label);
        attributes.Add(nameof(Color), Color);
        if (MarkerClicked.HasDelegate)
        {
            attributes.AddEvent("clicked", _ => MarkerClicked.InvokeAsync());
        }
    }
}
