namespace Watchious.Controls;

/// <summary>SwiftUI's Text.DateStyle: what a Label shows of its Date, in the language and the format of the watch.</summary>
public enum DateStyle
{
    /// <summary>18:05</summary>
    Time,

    /// <summary>24 November 2026</summary>
    Date,

    /// <summary>How far away it is, in the two largest units: 2 hr 23 min.</summary>
    Relative,

    /// <summary>How long ago it was: +2 hours, or -2 hours when it is still to come.</summary>
    Offset,

    /// <summary>A clock that counts down to it and then up: 2:23:16.</summary>
    Timer,
}
