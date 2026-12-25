namespace Watchious.Controls;

// SwiftUI's Text.DateStyle: what a Label shows of its Date, in the language and the format of the watch.
public enum DateStyle
{
    // 18:05
    Time,

    // 24 November 2026
    Date,

    // How far away it is, in the two largest units: 2 hr 23 min.
    Relative,

    // How long ago it was: +2 hours, or -2 hours when it is still to come.
    Offset,

    // A clock that counts down to it and then up: 2:23:16.
    Timer,
}
