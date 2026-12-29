using Microsoft.Extensions.DependencyInjection;
using Watchious.Audio;
using Watchious.Essentials;
using Watchious.Glance;
using Watchious.Health;
using Watchious.Media;
using Watchious.Hosting;
using Watchious.Messaging;

namespace Watchious.DeviceTests;

public static class DeviceTestsApp
{
    public const string Channel = "tests";
    public const string ClientWithItsOwnHandler = "own handler";

    public static WatchiousApp CreateWatchiousApp()
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.UseWatchiousApp<TestsPage>();
        builder.Services.AddPhoneMessaging();
        builder.Services.AddAudio();
        builder.Services.AddMediaPlayer();
        builder.Services.AddWatchiousHealth();
        builder.AddWatchFace();
        builder.Services.AddHttpClient();
        builder.Services.AddHttpClient(ClientWithItsOwnHandler).ConfigurePrimaryHttpMessageHandler(() => new OwnHandler());
        builder.ConfigureNotifications(notifications => notifications.AddChannel(new Essentials.NotificationChannel(Channel, "Tests")));
        return builder.Build();
    }
}
