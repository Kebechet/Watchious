using Microsoft.Extensions.DependencyInjection;
using Watchious.Health;
using Watchious.Hosting;
using Watchious.Messaging;
using Watchious.Samples.HostEvents;

namespace Watchious.Samples.Counter;

public static class CounterApp
{
    public static WatchiousApp CreateWatchiousApp()
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.UseWatchiousApp<CounterPage>();
        builder.Services.AddPhoneMessaging();
        builder.Services.AddWatchiousHealth(options => options.WorkoutRoute = Routes.Workout());
        builder.Services.AddHostEvents();
        builder.Services.AddSingleton<ReportedErrors>();
        builder.Services.AddSingleton<IWatchiousErrorHandler>(services => services.GetRequiredService<ReportedErrors>());
        return builder.Build();
    }
}
