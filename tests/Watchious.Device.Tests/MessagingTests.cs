using System.Diagnostics;
using Watchious.Messaging;
using Xunit;

namespace Watchious.DeviceTests;

// No phone is connected to the emulator or the simulator: FakePhone hands the watch's own classes what a phone's Data Layer or
// WatchConnectivity would.
public sealed class MessagingTests(IPhoneMessaging messaging)
{
    // The plugin's application context may have values that aren't strings.
    private const string Json = """{"text":"Žltý \"kôň\" 🐎","number":12,"yes":true,"list":[1,2]}""";

    private static readonly Dictionary<string, string> Expected = new()
    {
        ["text"] = "Žltý \"kôň\" 🐎",
        ["number"] = "12",
        ["yes"] = "true",
        ["list"] = "[1,2]",
    };

    public async Task MessageOfThePhoneArrives()
    {
        // Arrange
        var received = new TaskCompletionSource<PhoneMessageReceivedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnMessageReceived(object? sender, PhoneMessageReceivedEventArgs args) => received.TrySetResult(args);
        messaging.MessageReceived += OnMessageReceived;
        try
        {
            // Act
            FakePhone.SendMessage(Json);
            var args = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));

            // Assert
            Assert.Equal(Expected, args.Message);
            Assert.False(args.ExpectsReply);
        }
        finally
        {
            messaging.MessageReceived -= OnMessageReceived;
        }
    }

    public async Task ApplicationContextOfThePhoneArrives()
    {
        // Arrange
        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnApplicationContextChanged(object? sender, EventArgs args) => changed.TrySetResult();
        messaging.ApplicationContextChanged += OnApplicationContextChanged;
        try
        {
            // Act
            FakePhone.UpdateApplicationContext(Json);
            await changed.Task.WaitAsync(TimeSpan.FromSeconds(10));

            // Assert
            Assert.Equal(Expected, messaging.ReceivedApplicationContext);
        }
        finally
        {
            messaging.ApplicationContextChanged -= OnApplicationContextChanged;
        }
    }

    public async Task UserInfoOfThePhoneArrivesOnce()
    {
        // Arrange
        FakePhone.TransferUserInfo(Json);
        var received = new List<IReadOnlyDictionary<string, string>>();
        void OnUserInfoReceived(object? sender, PhoneUserInfoReceivedEventArgs args)
        {
            lock (received)
            {
                received.Add(args.UserInfo);
            }
        }

        // Act
        // It waits for the first subscriber.
        messaging.UserInfoReceived += OnUserInfoReceived;
        try
        {
            await Eventually.IsTrueAsync(() => received.Count > 0);
            await Task.Delay(500);
        }
        finally
        {
            messaging.UserInfoReceived -= OnUserInfoReceived;
        }

        // Assert
        Assert.Equal(Expected, Assert.Single(received));
    }

    public async Task AnswerReachesThePhone()
    {
        // Arrange
        Assert.SkipUnless(FakePhone.GetsAnswers, "An answer goes to a connected phone only.");
        void OnMessageReceived(object? sender, PhoneMessageReceivedEventArgs args) => _ = args.ReplyAsync(args.Message);
        messaging.MessageReceived += OnMessageReceived;
        try
        {
            // Act
            FakePhone.Ask("""{"question":"Žltý?"}""");

            // Assert
            await Eventually.IsTrueAsync(() => FakePhone.GetAnswer() is not null);
            Assert.Equal("""{"question":"Žltý?"}""", FakePhone.GetAnswer());
        }
        finally
        {
            messaging.MessageReceived -= OnMessageReceived;
        }
    }

    public async Task WithoutAPhoneAMessageFails()
    {
        // Arrange
        var message = new Dictionary<string, string> { ["key"] = "value" };

        // Act
        var isReachable = await messaging.IsPhoneReachableAsync();
        Assert.SkipWhen(isReachable, "A phone is connected.");
        var started = Stopwatch.GetTimestamp();

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => messaging.SendMessageAsync(message));
        await Assert.ThrowsAsync<InvalidOperationException>(() => messaging.SendMessageWithReplyAsync(message, TimeSpan.FromSeconds(30)));
        Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(20));
    }
}
