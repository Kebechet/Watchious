using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;
using Watchious.Health;
using Watchious.Hosting;
using Watchious.Messaging;
using Watchious.Push;
using Watchious.Samples.HostEvents;

namespace Watchious.Samples.Counter;

public static class CounterApp
{
    public static WatchiousApp CreateWatchiousApp()
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.UseWatchiousApp<CounterPage>();
        builder.Services.AddPhoneMessaging();
        builder.Services.AddPhoneMessageHandler<PhoneLog>();
        builder.Services.AddPhoneFileHandler<PhoneLog>();
        builder.Services.AddWatchiousHealth(options => options.WorkoutRoute = Routes.Workout());
        builder.Services.AddWorkoutHandler<WorkoutLog>();
        builder.Services.AddHeartRateHandler<HeartRateLog>();
        builder.Services.AddHostEvents();
        builder.Services.AddPushNotifications();
        builder.Services.AddPushHandler<PushLog>();
        builder.ConfigureNotifications(notifications => notifications.AddCategory(
            Reminders.CategoryId,
            new NotificationAction(Reminders.Done, "Done"),
            new NotificationAction(Reminders.Snooze, "Snooze"),
            new NotificationAction(Reminders.Reply, "Reply") { TextInput = new NotificationTextInput("How was it?", "Good", "Too hard") },
            new NotificationAction(Reminders.Open, "Open") { OpensApp = true })
            .AddChannel(new NotificationChannel(NotificationsPage.CoachChannel, "Coach") { Description = "Messages from your coach" })
            .AddChannel(new NotificationChannel(NotificationsPage.TipsChannel, "Tips") { Level = NotificationInterruptionLevel.Passive })
            .AddChannel(new NotificationChannel(NotificationsPage.UrgentChannel, "Urgent") { Level = NotificationInterruptionLevel.TimeSensitive }));
        builder.AddBackgroundTask<SyncTask>(SyncTask.Id);
        builder.AddBackgroundTransferHandler<TransferLog>();
        builder.Services.AddSingleton<SessionLog>();
        builder.Services.AddHostedService(services => services.GetRequiredService<SessionLog>());
        builder.Services.AddSingleton<Goals>();
        builder.Services.AddSingleton<Reminders>();
        builder.Services.AddSingleton<INotificationHandler>(services => services.GetRequiredService<Reminders>());
        builder.Services.AddSingleton<ReportedErrors>();
        builder.Services.AddSingleton<IWatchiousErrorHandler>(services => services.GetRequiredService<ReportedErrors>());
        return builder.Build();
    }
}
