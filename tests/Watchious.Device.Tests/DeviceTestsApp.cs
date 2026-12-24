using Watchious.Essentials;
using Watchious.Health;
using Watchious.Hosting;
using Watchious.Messaging;

namespace Watchious.DeviceTests;

public static class DeviceTestsApp
{
    public const string Channel = "tests";

    public static WatchiousApp CreateWatchiousApp()
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.UseWatchiousApp<TestsPage>();
        builder.Services.AddPhoneMessaging();
        builder.Services.AddWatchiousHealth();
        builder.ConfigureNotifications(notifications => notifications.AddChannel(new Essentials.NotificationChannel(Channel, "Tests")));
        return builder.Build();
    }
}
