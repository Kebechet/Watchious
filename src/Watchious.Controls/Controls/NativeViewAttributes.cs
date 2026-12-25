using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// What a NativeView sends to its SwiftUI view and its composable, as text, and the events that they send back.
[Experimental("WATCHIOUS032", UrlFormat = "https://github.com/Kebechet/Watchious/blob/main/docs/troubleshooting.md#watchious032")]
public sealed class NativeViewAttributes
{
    // The hosts add it too, so that a name never means one of a View's own attributes, also not one that a later version adds.
    private const string Prefix = "Native.";

    private readonly NativeView _view;
    private readonly RenderTreeBuilder _builder;
    private int _sequence;

    internal NativeViewAttributes(NativeView view, RenderTreeBuilder builder, int firstSequence)
    {
        _view = view;
        _builder = builder;
        _sequence = firstSequence;
    }

    // Without a value the view doesn't get the attribute.
    public void Add(string name, string? value)
    {
        _builder.AddAttribute(_sequence++, Prefix + name, value);
    }

    // "true" or "false".
    public void Add(string name, bool value)
    {
        Add(name, ProtocolValue.Of(value));
    }

    // With a point in every language: "2.5".
    public void Add(string name, double? value)
    {
        Add(name, ProtocolValue.Of(value));
    }

    // The view reads it with color(name), which also knows the theme's colors.
    public void Add(string name, Color? value)
    {
        Add(name, value?.ToProtocol());
    }

    public void AddEvent(string name, Func<NativeEventArgs, Task> handler)
    {
        AddEvent(name, EventCallback.Factory.Create(_view, handler));
    }

    public void AddEvent(string name, EventCallback<NativeEventArgs> callback)
    {
        _builder.AddAttribute(_sequence++, $"on{Prefix}{name}", callback);
    }
}
