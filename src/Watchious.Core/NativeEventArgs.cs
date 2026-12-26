namespace Watchious;

/// <summary>What a control on the watch sends with an event.</summary>
/// <param name="name">The event's name, such as "click".</param>
/// <param name="value">What the control sends with it, such as the new text of a TextField.</param>
public sealed class NativeEventArgs(string name, string? value) : EventArgs
{
    /// <summary>The event's name, such as "click".</summary>
    public string Name { get; } = name;

    /// <summary>What the control sends with it, such as the new text of a TextField.</summary>
    public string? Value { get; } = value;
}
