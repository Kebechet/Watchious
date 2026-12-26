using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;

namespace Watchious.Testing;

/// <summary>The watch of a TestWatch, and how the app starts on it.</summary>
public sealed class TestWatchOptions : WatchScreenOptions
{
    /// <summary>Which watch it is.</summary>
    public WatchPlatform Platform { get; set; } = WatchPlatform.WearOS;

    /// <summary>The watch's language and formats, whatever those of the computer are: "sk", "ar-EG".</summary>
    public string Language { get; set; } = "en-US";

    /// <summary>The state the watch is in from the start. The same object changes it later (TestWatch.Device).</summary>
    public TestDevice Device { get; set; } = new();

    /// <summary>
    /// Adds services after the app's own, so that a test can replace any of them: services.AddSingleton&lt;IWeather&gt;(new
    /// FakeWeather()). A TimeProvider here is also the clock of the stand-ins for the watch APIs.
    /// </summary>
    public Action<IServiceCollection>? ConfigureServices { get; set; }

    /// <summary>
    /// Where the app project's GPX files and phone.json are. By default next to the test, where the build puts them.
    /// </summary>
    public string SimulationDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "Simulation");
}
