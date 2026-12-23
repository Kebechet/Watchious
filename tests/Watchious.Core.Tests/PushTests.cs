using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Essentials;
using Watchious.Hosting;
using Watchious.Push;
using Xunit;

namespace Watchious.Core.Tests;

// The shared part of Watchious.Push: what reaches the app's handlers and pages.
public sealed class PushTests
{
    private static readonly PushMessage Message = new("Coach", "Time to run", new Dictionary<string, string> { ["plan"] = "5k" });

    [Fact]
    public async Task HandleAsync_CallsTheHandlersBeforeThePages()
    {
        // Arrange
        var log = new List<string>();
        await using var app = CreateApp(log);
        var receiver = app.Services.GetRequiredService<PushReceiver>();
        receiver.NotificationReceived += (_, args) => log.Add($"page {args.Message.Data["plan"]}");

        // Act
        await receiver.HandleAsync(Message);

        // Assert
        log.ShouldBe(["handler Coach", "page 5k"]);
    }

    [Fact]
    public async Task HandleAsync_WithAHandlerThatThrows_ReportsItAndTellsThePages()
    {
        // Arrange
        var log = new List<string>();
        var errors = new RecordingErrorHandler();
        await using var app = CreateApp(log, errors);
        var receiver = app.Services.GetRequiredService<PushReceiver>();
        receiver.NotificationReceived += (_, _) => log.Add("page");

        // Act
        await receiver.HandleAsync(Message with { Title = "throw" });

        // Assert
        log.ShouldBe(["page"]);
        errors.Exceptions.ShouldHaveSingleItem().Message.ShouldBe("No server");
    }

    // The watch ends an app that never says that it is done with a push.
    [Fact]
    public async Task HandleAsync_WithAHandlerThatNeverEnds_StopsWaiting()
    {
        // Arrange
        var log = new List<string>();
        var errors = new RecordingErrorHandler();
        await using var app = CreateApp(log, errors);
        var receiver = app.Services.GetRequiredService<PushReceiver>();
        receiver.HandlerTime = TimeSpan.FromMilliseconds(50);

        // Act
        await receiver.HandleAsync(Message with { Title = "hang" }).WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        // Assert
        log.ShouldBe(["cancelled"]);
        errors.Exceptions.ShouldHaveSingleItem().ShouldBeOfType<TimeoutException>();
    }

    [Theory]
    [InlineData("coach", "coach")]
    [InlineData("gone", null)]
    [InlineData(null, null)]
    public async Task ShowAsync_WithAnUnknownChannel_UsesTheDefaultOne(string? channelId, string? expected)
    {
        // Arrange
        await using var app = CreateApp([]);
        var receiver = app.Services.GetRequiredService<PushReceiver>();
        var notifications = (RecordingNotifications)app.Services.GetRequiredService<ILocalNotifications>();

        // Act
        await receiver.ShowAsync(new LocalNotification(1, "Coach") { ChannelId = channelId });

        // Assert
        notifications.Shown.ShouldHaveSingleItem().ChannelId.ShouldBe(expected);
    }

    [Fact]
    public async Task HandleTokenAsync_TellsOnlyOfAChange()
    {
        // Arrange
        var log = new List<string>();
        await using var app = CreateApp(log);
        var receiver = app.Services.GetRequiredService<PushReceiver>();
        receiver.TokenChanged += (_, args) => log.Add($"page {args.Token}");

        // Act
        await receiver.HandleTokenAsync("a");
        await receiver.HandleTokenAsync("a");
        var beforeTheChange = log.Count;
        await receiver.HandleTokenAsync("b");
        receiver.ForgetToken();
        await receiver.HandleTokenAsync("c");

        // Assert
        beforeTheChange.ShouldBe(0);
        log.ShouldBe(["handler token b", "page b"]);
    }

    [Fact]
    public async Task Preview_HasNoPush()
    {
        // Arrange
        await using var app = CreateApp([]);

        // Act
        var push = app.Services.GetRequiredService<IPushNotifications>();

        // Assert
        push.IsSupported.ShouldBeFalse();
        await Should.ThrowAsync<FeatureNotSupportedException>(() => push.RegisterAsync(TestContext.Current.CancellationToken));
    }

    private static WatchiousApp CreateApp(List<string> log, RecordingErrorHandler? errors = null)
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.UseWatchiousApp<ReadingPage>();
        builder.Services.AddPushNotifications();
        builder.Services.AddPushHandler<RecordingPushHandler>();
        builder.Services.AddSingleton(log);
        builder.Services.AddSingleton<IPreferences, MemoryPreferences>();
        builder.Services.AddSingleton<ILocalNotifications, RecordingNotifications>();
        builder.ConfigureNotifications(notifications => notifications.AddChannel(new NotificationChannel("coach", "Coach")));
        builder.Services.AddSingleton<IWatchiousErrorHandler>(errors ?? new RecordingErrorHandler());
        return builder.Build();
    }

    private sealed class RecordingNotifications : ILocalNotifications
    {
        public event EventHandler<NotificationTappedEventArgs>? NotificationTapped
        {
            add { }
            remove { }
        }

        public event EventHandler<NotificationActionEventArgs>? ActionInvoked
        {
            add { }
            remove { }
        }

        public List<LocalNotification> Shown { get; } = [];

        public bool IsSupported => true;

        public bool CanScheduleExactAlarms => true;

        public Task<bool> RequestPermissionAsync()
        {
            return Task.FromResult(true);
        }

        public Task<bool> RequestExactAlarmPermissionAsync()
        {
            return Task.FromResult(true);
        }

        public Task ShowAsync(LocalNotification notification)
        {
            Shown.Add(notification);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<LocalNotification>> GetPendingAsync()
        {
            return Task.FromResult<IReadOnlyList<LocalNotification>>([]);
        }

        public void Cancel(int id)
        {
        }

        public void CancelAll()
        {
        }
    }

    private sealed class RecordingPushHandler(List<string> log) : IPushHandler
    {
        public Task OnReceivedAsync(PushMessage message, CancellationToken cancellationToken)
        {
            if (message.Title == "throw")
            {
                throw new InvalidOperationException("No server");
            }

            if (message.Title == "hang")
            {
                cancellationToken.Register(() => log.Add("cancelled"));
                return Task.Delay(Timeout.Infinite, CancellationToken.None);
            }

            log.Add($"handler {message.Title}");
            return Task.CompletedTask;
        }

        public Task OnTokenChangedAsync(string token, CancellationToken cancellationToken)
        {
            log.Add($"handler token {token}");
            return Task.CompletedTask;
        }
    }
}
