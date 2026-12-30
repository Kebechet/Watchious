using Maui.Health;
using Maui.Health.Services;
using Plugin.Maui.WearableMessaging;

namespace Watchious.Samples.Phone;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseWearableMessaging();
        builder.Services.AddHealth();
#if ANDROID
        builder.Services.AddSingleton<WatchWorkouts>();
#endif
        builder.Services.AddSingleton<MainPage>();

        var app = builder.Build();
        // iOS starts the app in the background for a workout on the watch, and gives it only to an app that waits by then.
        app.Services.GetRequiredService<IHealthService>().MirroredWorkouts.Listen();
        return app;
    }
}
