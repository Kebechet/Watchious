using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Essentials;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// What the user did with a notification, from the host to the app's handlers and the events of ILocalNotifications.
public sealed class NotificationResponseTests
{
    private static readonly Dictionary<string, string> Data = new() { ["set"] = "3" };

    [Fact]
    public async Task Action_ReachesTheHandlerWithItsTextAndData()
    {
        // Arrange
        var handler = new RecordingHandler();
        await using var app = CreateApp(handler);

        // Act
        await Responses(app).HandleAsync(new NotificationResponse(7, "reply", "Too hard", Data));

        // Assert
        var action = handler.Actions.ShouldHaveSingleItem();
        action.Id.ShouldBe(7);
        action.ActionId.ShouldBe("reply");
        action.Text.ShouldBe("Too hard");
        action.Data["set"].ShouldBe("3");
        handler.Taps.ShouldBeEmpty();
    }

    [Fact]
    public async Task Tap_WithoutData_ReachesTheHandlerWithEmptyData()
    {
        // Arrange
        var handler = new RecordingHandler();
        await using var app = CreateApp(handler);

        // Act
        await Responses(app).HandleAsync(new NotificationResponse(7, null, null, null));

        // Assert
        handler.Taps.ShouldHaveSingleItem().Data.ShouldBeEmpty();
        handler.Actions.ShouldBeEmpty();
    }

    [Fact]
    public async Task HandleAsync_CompletesAfterAnAsyncHandlerAndThenRaisesTheEvent()
    {
        // Arrange
        var handler = new RecordingHandler { Delay = new TaskCompletionSource() };
        await using var app = CreateApp(handler);
        var responses = Responses(app);
        var raised = new List<NotificationActionEventArgs>();
        EventHandler<NotificationActionEventArgs> onAction = (_, e) => raised.Add(e);
        responses.ActionInvoked += onAction;

        // Act
        var handling = responses.HandleAsync(new NotificationResponse(7, "done", null, Data));
        var isCompletedEarly = handling.IsCompleted;
        var raisedEarly = raised.Count;
        handler.Delay.SetResult();
        await handling;
        responses.ActionInvoked -= onAction;
        await responses.HandleAsync(new NotificationResponse(8, "done", null, Data));

        // Assert
        isCompletedEarly.ShouldBeFalse();
        raisedEarly.ShouldBe(0);
        raised.ShouldHaveSingleItem().Id.ShouldBe(7);
    }

    [Fact]
    public async Task WithoutAHandler_ATapWaitsForTheFirstSubscriberOnly()
    {
        // Arrange
        await using var app = CreateApp();
        var responses = Responses(app);
        var first = new List<int>();
        var second = new List<int>();
        EventHandler<NotificationTappedEventArgs> onTapped = (_, e) => first.Add(e.Id);
        EventHandler<NotificationTappedEventArgs> onTappedToo = (_, e) => second.Add(e.Id);

        // Act
        await responses.HandleAsync(new NotificationResponse(1, null, null, null));
        responses.Tapped += onTapped;
        responses.Tapped += onTappedToo;
        await responses.HandleAsync(new NotificationResponse(2, null, null, null));
        responses.Tapped -= onTapped;
        responses.Tapped -= onTappedToo;

        // Assert
        first.ShouldBe([1, 2]);
        second.ShouldBe([2]);
    }

    [Fact]
    public async Task WithAHandler_NothingWaitsForASubscriber()
    {
        // Arrange
        await using var app = CreateApp(new RecordingHandler());
        var responses = Responses(app);
        var raised = 0;
        EventHandler<NotificationActionEventArgs> onAction = (_, _) => raised++;

        // Act
        await responses.HandleAsync(new NotificationResponse(1, "done", null, null));
        responses.ActionInvoked += onAction;
        responses.ActionInvoked -= onAction;

        // Assert
        raised.ShouldBe(0);
    }

    [Fact]
    public async Task HandlerThatThrows_IsReportedAndTheNextOneStillRuns()
    {
        // Arrange
        var errors = new RecordingErrorHandler();
        var second = new RecordingHandler();
        await using var app = CreateApp([new RecordingHandler { Exception = new InvalidOperationException("No set") }, second], errors);

        // Act
        await Responses(app).HandleAsync(new NotificationResponse(1, "done", null, null));

        // Assert
        errors.Exceptions.ShouldHaveSingleItem().Message.ShouldBe("No set");
        second.Actions.Count.ShouldBe(1);
    }

    [Fact]
    public void AddCategory_WithTheIdOfAnotherOne_Throws()
    {
        // Arrange
        var options = new NotificationOptions().AddCategory("reminder", new NotificationAction("done", "Done"));

        // Act
        var add = () => options.AddCategory("reminder");

        // Assert
        add.ShouldThrow<ArgumentException>().Message.ShouldContain("reminder");
    }

    [Fact]
    public void ThrowIfUnknown_TakesOnlyAddedCategoriesAndChannels()
    {
        // Arrange
        var options = new NotificationOptions()
            .AddCategory("reminder", new NotificationAction("done", "Done"))
            .AddChannel(new NotificationChannel("coach", "Coach"));

        // Act
        var none = () => options.ThrowIfUnknown(new LocalNotification(1, "Next set"));
        var added = () => options.ThrowIfUnknown(new LocalNotification(1, "Next set") { CategoryId = "reminder", ChannelId = "coach" });
        var unknown = () => options.ThrowIfUnknown(new LocalNotification(1, "Next set") { CategoryId = "remindr" });
        var unknownChannel = () => options.ThrowIfUnknown(new LocalNotification(1, "Next set") { ChannelId = "coahc" });

        // Assert
        none.ShouldNotThrow();
        added.ShouldNotThrow();
        unknown.ShouldThrow<ArgumentException>().Message.ShouldContain("remindr");
        unknownChannel.ShouldThrow<ArgumentException>().Message.ShouldContain("coahc");
    }

    private static NotificationResponses Responses(WatchiousApp app)
    {
        return app.Services.GetRequiredService<NotificationResponses>();
    }

    private static WatchiousApp CreateApp(params RecordingHandler[] handlers)
    {
        return CreateApp(handlers, new RecordingErrorHandler());
    }

    private static WatchiousApp CreateApp(RecordingHandler[] handlers, RecordingErrorHandler errors)
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.UseWatchiousApp<ReadingPage>();
        builder.Services.AddSingleton<IWatchiousErrorHandler>(errors);
        foreach (var handler in handlers)
        {
            builder.Services.AddSingleton<INotificationHandler>(handler);
        }

        return builder.Build();
    }

    private sealed class RecordingHandler : INotificationHandler
    {
        public ConcurrentQueue<NotificationTappedEventArgs> Taps { get; } = [];

        public ConcurrentQueue<NotificationActionEventArgs> Actions { get; } = [];

        public TaskCompletionSource? Delay { get; init; }

        public Exception? Exception { get; init; }

        public Task OnTappedAsync(NotificationTappedEventArgs notification)
        {
            Taps.Enqueue(notification);
            return Task.CompletedTask;
        }

        public async Task OnActionAsync(NotificationActionEventArgs action)
        {
            if (Exception is not null)
            {
                throw Exception;
            }

            Actions.Enqueue(action);
            if (Delay is not null)
            {
                await Delay.Task;
            }
        }
    }
}
