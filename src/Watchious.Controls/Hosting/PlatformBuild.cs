namespace Watchious.Hosting;

// How the app was built, which its host knows and registers. Only a Debug build shows exceptions on the screen.
public sealed record PlatformBuild(bool IsDebug);
