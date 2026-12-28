using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Watchious.ActivityRecognition;
using Watchious.AppIntents;
using Watchious.Audio;
using Watchious.Authentication;
using Watchious.Bluetooth;
using Watchious.Essentials;
using Watchious.FoundationModels;
using Watchious.Glance;
using Watchious.Health;
using Watchious.Hosting;
using Watchious.InAppBilling;
using Watchious.Maps;
using Watchious.Media;
using Watchious.Messaging;
using Watchious.Push;
using Watchious.Samples.Counter.Resources;
using Watchious.Samples.HostEvents;

namespace Watchious.Samples.Counter;

public static class CounterApp
{
    // The Assistant page's server (samples/Watchious.Samples.AssistantServer) on the developer's computer. The preview and the watchOS
    // simulator reach it here, an emulator after "adb reverse tcp:5294 tcp:5294". A real watch needs an https address.
    private static readonly Uri AssistantServer = new("http://localhost:5294/");

    // What the Store page sells in the preview and in tests. A watch asks App Store Connect or the Play Console for its own.
    private static readonly Product[] StoreProducts =
    [
        new()
        {
            Id = StorePage.PlusMonthly,
            Name = "Monthly",
            Price = 1.99m,
            CurrencyCode = "EUR",
            FormattedPrice = "€1.99",
            Period = new BillingPeriod(1, BillingPeriodUnit.Month),
            IntroductoryPrices = [new IntroductoryPrice(0, "€0.00", new BillingPeriod(1, BillingPeriodUnit.Week), 1)],
        },
        new()
        {
            Id = StorePage.PlusYearly,
            Name = "Yearly",
            Price = 14.99m,
            CurrencyCode = "EUR",
            FormattedPrice = "€14.99",
            Period = new BillingPeriod(1, BillingPeriodUnit.Year),
        },
        new() { Id = StorePage.Coffee, Name = "Coffee", Price = 0.99m, CurrencyCode = "EUR", FormattedPrice = "€0.99" },
    ];

    public static WatchiousApp CreateWatchiousApp()
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.UseWatchiousApp<CounterPage>();
        builder.Services.AddPhoneMessaging();
        builder.Services.AddPhoneMessageHandler<PhoneLog>();
        builder.Services.AddPhoneFileHandler<PhoneLog>();
        builder.Services.AddOAuthSignIn(Account.Configure);
        builder.Services.AddPhoneMessageHandler<AccountFromPhone>();
        builder.Services
            .AddChatClient(services => new BackendChatClient(
                new HttpClient { BaseAddress = AssistantServer }, services.GetRequiredService<IOAuthSignIn>()))
            .UseFunctionInvocation();
        builder.Services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(20) });
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<WeatherService>();
        builder.Services.AddWatchiousHealth(options => options.WorkoutRoute = Routes.Workout());
        builder.Services.AddWorkoutHandler<WorkoutLog>();
        builder.Services.AddHeartRateHandler<HeartRateLog>();
        builder.Services.AddHostEvents();
        builder.Services.AddActivityRecognition();
        builder.Services.AddAudio();
        builder.Services.AddMediaPlayer();
        builder.Services.AddPrivateCloudCompute();
        builder.Services.AddBluetooth();
        builder.Services.AddAppleSignIn();
        builder.Services.AddCredentialManager(simulatedCredentials: [new PasswordCredential("sam@example.com", "made up")]);
        builder.Services.AddInAppBilling(simulatedProducts: StoreProducts);
        builder.Services.AddMaps();
        builder.Services.AddPushNotifications();
        builder.Services.AddPushHandler<PushLog>();
        builder.Services.AddSingleton<Taps>();
        builder.Services.AddSingleton<Breaks>();
        builder.Services.AddSingleton<WorkoutSound>();
        builder.Services.AddSingleton<WalkRecorder>();
        builder.Services.AddPhoneMessageHandler<BreakFromAfar>();
        builder.Services.AddPushHandler<BreakFromAfar>();
        // The license is beside it (samples/Watchious.Samples.Counter.App/Resources/Fonts).
        builder.ConfigureFonts(fonts => fonts.AddFont("BebasNeue-Regular.ttf", "Bebas"));
        builder.UseWatchiousTexts<Strings>();
        builder.ConfigureNotifications((notifications, services) =>
        {
            var texts = services.GetRequiredService<IStringLocalizer<Strings>>();
            notifications.AddCategory("plain");
            notifications.AddCategory(
                Reminders.CategoryId,
                new NotificationAction(Reminders.Done, texts["Done"]),
                new NotificationAction(Reminders.Snooze, texts["Snooze"]),
                new NotificationAction(Reminders.Reply, texts["Reply"]) { TextInput = new NotificationTextInput(texts["HowWasIt"], texts["Good"], texts["TooHard"]) },
                new NotificationAction(Reminders.Open, texts["Open"]) { OpensApp = true })
                .AddChannel(new NotificationChannel(NotificationsPage.CoachChannel, texts["Coach"]) { Description = texts["CoachDescription"] })
                .AddChannel(new NotificationChannel(NotificationsPage.TipsChannel, texts["Tips"]) { Level = NotificationInterruptionLevel.Passive })
                .AddChannel(new NotificationChannel(NotificationsPage.UrgentChannel, texts["Urgent"]) { Level = NotificationInterruptionLevel.TimeSensitive })
                .AddChannel(new NotificationChannel(NotificationsPage.ChimeChannel, texts["Chime"]) { Sound = "chime" });
        });
        builder.AddNotificationView<NextSetView>(Reminders.CategoryId, isInteractive: true);
        builder.AddNotificationView<NextSetView>("plain");
        builder.AddComplication<TapsComplication>(TapsComplication.Id);
        builder.AddComplication<BreakComplication>(BreakComplication.Id);
        builder.AddGlanceCard<TodayCard>(TodayCard.Id);
        builder.AddControlToggle<SoundToggle>(SoundToggle.Id);
        builder.AddControlToggle<SoundToggle>("dotted");
        builder.AddControlToggle<SoundToggle>("seen");
        builder.AddControlToggle<SoundToggle>("anywhere");
        builder.AddAppIntent<AddTap>(AddTap.Id);
        builder.AddAppIntent<StartBreak>(StartBreak.Id);
        builder.AddAppIntent<StartRun>(StartRun.Id);
        builder.AddAppIntent<PauseWorkout>(PauseWorkout.Id);
        builder.AddAppIntent<ResumeWorkout>(ResumeWorkout.Id);
        builder.AddAppIntent<MarkLap>(MarkLap.Id);
        builder.AddBackgroundTask<SyncTask>(SyncTask.Id);
        builder.AddBackgroundTransferHandler<TransferLog>();
        builder.Services.AddSingleton<SessionLog>();
        builder.Services.AddHostedService(services => services.GetRequiredService<SessionLog>());
        builder.Services.AddSingleton<Goals>();
        builder.Services.AddSingleton<Alarms>();
        builder.Services.AddSingleton<Reminders>();
        builder.Services.AddSingleton<INotificationHandler>(services => services.GetRequiredService<Reminders>());
        builder.Services.AddSingleton<ReportedErrors>();
        builder.Services.AddSingleton<IWatchiousErrorHandler>(services => services.GetRequiredService<ReportedErrors>());
        return builder.Build();
    }
}
