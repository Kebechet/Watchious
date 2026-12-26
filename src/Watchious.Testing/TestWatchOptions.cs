using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;

namespace Watchious.Testing;

public sealed class TestWatchOptions : WatchScreenOptions
{
    public WatchPlatform Platform { get; set; } = WatchPlatform.WearOS;

    // The watch's language and formats, whatever those of the computer are: "sk", "ar-EG".
    public string Language { get; set; } = "en-US";

    // The page to open on top of the app's first one, as a tapped notification does: "/session/calm/3".
    public string? Route { get; set; }

    // The state the watch is in from the start. The same object changes it later (TestWatch.Device).
    public TestDevice Device { get; set; } = new();

    // After the app's own services, so that a test can replace any of them: services.AddSingleton<IWeather>(new FakeWeather()).
    // A TimeProvider here is also the clock of the stand-ins for the watch APIs.
    public Action<IServiceCollection>? ConfigureServices { get; set; }

    // Where the app project's GPX files and phone.json are. By default next to the test, where the build puts them.
    public string SimulationDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "Simulation");
}
