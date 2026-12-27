namespace Watchious.Testing;

// What the app said to an event. The Problem is what kept it from its handler. The Rest ends once the app has done what the event makes it
// do, which may take longer than a test waits for it.
internal sealed record EventAnswer(string? Problem, Task Rest);
