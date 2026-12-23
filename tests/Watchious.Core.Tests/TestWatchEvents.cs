using Watchious.Essentials;

namespace Watchious.Core.Tests;

internal static class TestWatchEvents
{
    // Throws a handler's exception on, so a failing assertion inside a handler fails its test.
    public static WatchEvents Unguarded { get; } = new((eventName, exception) =>
        throw new InvalidOperationException($"A handler of {eventName} threw.", exception));
}
