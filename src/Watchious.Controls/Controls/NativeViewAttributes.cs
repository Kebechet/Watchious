using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// What a NativeView or a NativePart sends to the SwiftUI view and the composable, as text, and the events that they send back.
/// </summary>
[Experimental("WATCHIOUS032", UrlFormat = "https://github.com/Kebechet/Watchious/blob/main/docs/troubleshooting.md#watchious032")]
public sealed class NativeViewAttributes
{
    // The hosts add it too, so that a name never means one of a View's own attributes, also not one that a later version adds.
    private const string Prefix = "Native.";

    private readonly ComponentBase _control;
    private readonly RenderTreeBuilder _builder;
    private int _sequence;

    internal NativeViewAttributes(ComponentBase control, RenderTreeBuilder builder, int firstSequence)
    {
        _control = control;
        _builder = builder;
        _sequence = firstSequence;
    }

    /// <summary>Sends a text. Without a value the view doesn't get the attribute.</summary>
    /// <param name="name">The name under which the native view reads it.</param>
    /// <param name="value">The text.</param>
    public void Add(string name, string? value)
    {
        _builder.AddAttribute(_sequence++, Prefix + name, value);
    }

    /// <summary>Sends "true" or "false".</summary>
    /// <param name="name">The name under which the native view reads it.</param>
    /// <param name="value">The value.</param>
    public void Add(string name, bool value)
    {
        Add(name, ProtocolValue.Of(value));
    }

    /// <summary>
    /// Sends a number, with a point in every language: "2.5". Without a value the view doesn't get the attribute.
    /// </summary>
    /// <param name="name">The name under which the native view reads it.</param>
    /// <param name="value">The number.</param>
    public void Add(string name, double? value)
    {
        Add(name, ProtocolValue.Of(value));
    }

    /// <summary>Sends a color. The view reads it with color(name), which also knows the theme's colors.</summary>
    /// <param name="name">The name under which the native view reads it.</param>
    /// <param name="value">The color.</param>
    public void Add(string name, Color? value)
    {
        Add(name, value?.ToProtocol());
    }

    /// <summary>Adds an event that the native view can raise.</summary>
    /// <param name="name">The event's name, as the native view raises it.</param>
    /// <param name="handler">What to do then. It gets the value that the native view sent.</param>
    public void AddEvent(string name, Func<NativeEventArgs, Task> handler)
    {
        AddEvent(name, EventCallback.Factory.Create(_control, handler));
    }

    /// <summary>Adds an event that the native view can raise, for a parameter of the control.</summary>
    /// <param name="name">The event's name, as the native view raises it.</param>
    /// <param name="callback">The parameter. Nothing is added when the page doesn't use it.</param>
    public void AddEvent(string name, EventCallback<NativeEventArgs> callback)
    {
        _builder.AddAttribute(_sequence++, $"on{Prefix}{name}", callback);
    }
}
