using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Essentials;
using Watchious.Messaging;
using Xunit;

namespace Watchious.Core.Tests;

// The Wear OS Data Layer format of Plugin.Maui.WearableMessaging, the phone side Watchious talks to: its
// WearableMessagingImplementation (Android) serializes Dictionary<string, string> to JSON on "/message", correlates
// answers with "_requestId"/"_replyToId", and keeps the application context as JSON in "/application_context".
public sealed class MessagingTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-messaging").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task SendMessage_SendsTheJsonThePluginReads()
    {
        // Arrange
        var phone = new FakePhone();
        var messaging = CreateMessaging(phone);

        // Act
        await messaging.SendMessageAsync(new Dictionary<string, string> { ["action"] = "start", ["reps"] = "10" });

        // Assert
        var (path, data) = phone.SentMessages.ShouldHaveSingleItem();
        path.ShouldBe("/message");
        JsonSerializer.Deserialize<Dictionary<string, string>>(data).ShouldBe(
            new Dictionary<string, string> { ["action"] = "start", ["reps"] = "10" },
            ignoreOrder: true);
    }

    [Fact]
    public async Task SendMessageWithReply_ReturnsThePhonesAnswer()
    {
        // Arrange
        var phone = new FakePhone();
        var messaging = CreateMessaging(phone);
        phone.AnswerRequests(messaging, request => new Dictionary<string, string> { ["status"] = "ok", ["echo"] = request["action"] });

        // Act
        var answer = await messaging.SendMessageWithReplyAsync(new Dictionary<string, string> { ["action"] = "sync" });

        // Assert
        answer["status"].ShouldBe("ok");
        answer["echo"].ShouldBe("sync");
        var request = JsonSerializer.Deserialize<Dictionary<string, string>>(phone.SentMessages.Single().Data)!;
        request.ShouldContainKey("_requestId");
    }

    [Fact]
    public async Task SendMessageWithReply_NoAnswer_TimesOut()
    {
        // Arrange
        var messaging = CreateMessaging(new FakePhone());

        // Act
        var send = () => messaging.SendMessageWithReplyAsync(new Dictionary<string, string> { ["action"] = "sync" }, TimeSpan.FromMilliseconds(50));

        // Assert
        await send.ShouldThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task MessageFromThePhoneThatWaits_IsAnsweredWithItsRequestId()
    {
        // Arrange
        var phone = new FakePhone();
        var messaging = CreateMessaging(phone);
        PhoneMessageReceivedEventArgs? received = null;
        void OnMessageReceived(object? sender, PhoneMessageReceivedEventArgs args) => received = args;
        messaging.MessageReceived += OnMessageReceived;

        // Act
        await messaging.OnMessageAsync("phone/1", "/message", Encoding.UTF8.GetBytes("""{"action":"ping","_requestId":"abc"}"""));
        await received!.ReplyAsync(new Dictionary<string, string> { ["action"] = "pong" });
        messaging.MessageReceived -= OnMessageReceived;

        // Assert
        received.ExpectsReply.ShouldBeTrue();
        var answer = JsonSerializer.Deserialize<Dictionary<string, string>>(phone.SentMessages.Single().Data)!;
        answer["_replyToId"].ShouldBe("abc");
        answer["action"].ShouldBe("pong");
    }

    [Fact]
    public async Task MessageFromThePhone_WithoutRequestId_ExpectsNoReply()
    {
        // Arrange
        var messaging = CreateMessaging(new FakePhone());
        PhoneMessageReceivedEventArgs? received = null;
        void OnMessageReceived(object? sender, PhoneMessageReceivedEventArgs args) => received = args;
        messaging.MessageReceived += OnMessageReceived;

        // Act
        await messaging.OnMessageAsync("phone/1", "/message", Encoding.UTF8.GetBytes("""{"action":"ping"}"""));
        messaging.MessageReceived -= OnMessageReceived;

        // Assert
        received!.Message["action"].ShouldBe("ping");
        received.ExpectsReply.ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateApplicationContext_PutsTheDataItemThePluginReads()
    {
        // Arrange
        var phone = new FakePhone();
        var messaging = CreateMessaging(phone);

        // Act
        await messaging.UpdateApplicationContextAsync(new Dictionary<string, string> { ["goal"] = "5000" });

        // Assert
        var (path, values) = phone.DataItems.ShouldHaveSingleItem();
        path.ShouldBe("/application_context");
        JsonSerializer.Deserialize<Dictionary<string, string>>(values["context"])!["goal"].ShouldBe("5000");
        long.Parse(values["timestamp"]).ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task ApplicationContextFromThePhone_ReadsItsValuesAsText()
    {
        // Arrange
        var messaging = CreateMessaging(new FakePhone());
        var changes = 0;
        void OnChanged(object? sender, EventArgs args) => changes++;
        messaging.ApplicationContextChanged += OnChanged;

        // Act: the plugin serializes Dictionary<string, object>, so values may be numbers or booleans.
        var values = new Dictionary<string, string> { ["context"] = """{"name":"Leg day","sets":4,"done":false}""", ["timestamp"] = "1763700000000" };
        await messaging.OnDataItemAsync("wear://phone/application_context", "/application_context", values);
        messaging.ApplicationContextChanged -= OnChanged;

        // Assert
        changes.ShouldBe(1);
        messaging.ReceivedApplicationContext.ShouldBe(
            new Dictionary<string, string> { ["name"] = "Leg day", ["sets"] = "4", ["done"] = "false" },
            ignoreOrder: true);
    }

    [Fact]
    public async Task TransferUserInfo_PutsADataItemOfItsOwnForEach()
    {
        // Arrange
        var phone = new FakePhone();
        var messaging = CreateMessaging(phone);

        // Act
        await messaging.TransferUserInfoAsync(new Dictionary<string, string> { ["workout"] = "5k" });
        await messaging.TransferUserInfoAsync(new Dictionary<string, string> { ["workout"] = "10k" });

        // Assert
        phone.DataItems.Count.ShouldBe(2);
        var (path, values) = phone.DataItems[0];
        path.ShouldBe($"/userinfo/{values["timestamp"]}_{values["id"]}");
        JsonSerializer.Deserialize<Dictionary<string, string>>(values["userinfo"])!["workout"].ShouldBe("5k");
        phone.DataItems[1].Path.ShouldNotBe(path);
    }

    [Fact]
    public async Task UserInfoFromThePhone_GoesToTheHandlersBeforeThePages_AndLeavesTheDataLayer()
    {
        // Arrange
        var log = new List<string>();
        var phone = new FakePhone();
        var messaging = CreateMessaging(phone, log);
        void OnUserInfo(object? sender, PhoneUserInfoReceivedEventArgs args) => log.Add($"page {args.UserInfo["n"]}");
        messaging.UserInfoReceived += OnUserInfo;

        // Act
        await ReceiveUserInfoAsync(messaging, 1);
        messaging.UserInfoReceived -= OnUserInfo;
        await ReceiveUserInfoAsync(messaging, 2);

        // Assert
        log.ShouldBe(["handler 1", "page 1", "handler 2"]);
        phone.DeletedDataItems.ShouldBe([UserInfoUri(1), UserInfoUri(2)]);
        ReadStoredUserInfos().ShouldBeNull();
    }

    // From the app's listener and from the service that starts a closed app.
    [Fact]
    public async Task WhatComesTwice_IsHandledOnce()
    {
        // Arrange
        var log = new List<string>();
        var time = new ManualTime();
        var messaging = CreateMessaging(new FakePhone(), log, time: time);
        var message = Encoding.UTF8.GetBytes("""{"n":"3"}""");

        // Act
        await Task.WhenAll(ReceiveUserInfoAsync(messaging, 1), ReceiveUserInfoAsync(messaging, 1));
        await Task.WhenAll(messaging.OnMessageAsync("phone/7", "/message", message), messaging.OnMessageAsync("phone/7", "/message", message));
        var once = log.ToArray();
        time.Now += TimeSpan.FromMinutes(2);
        await messaging.OnMessageAsync("phone/7", "/message", message);

        // Assert
        once.ShouldBe(["handler 1", "message 3"]);
        log.ShouldBe(["handler 1", "message 3", "message 3"]);
    }

    [Fact]
    public async Task UserInfo_InAnAppWithoutHandlers_WaitsForAPage_AlsoInALaterRun()
    {
        // Arrange
        var log = new List<string>();
        var firstRun = CreateMessaging(new FakePhone());
        await ReceiveUserInfoAsync(firstRun, 1);
        await ReceiveUserInfoAsync(firstRun, 2);
        var laterRun = CreateMessaging(new FakePhone());
        var bothCame = new TaskCompletionSource();
        void OnUserInfo(object? sender, PhoneUserInfoReceivedEventArgs args)
        {
            log.Add(args.UserInfo["n"]);
            if (log.Count == 2)
            {
                bothCame.SetResult();
            }
        }

        // Act
        laterRun.UserInfoReceived += OnUserInfo;
        await bothCame.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        await ReceiveUserInfoAsync(laterRun, 3);
        laterRun.UserInfoReceived -= OnUserInfo;

        // Assert
        log.ShouldBe(["1", "2", "3"]);
        ReadStoredUserInfos().ShouldBeNull();
    }

    [Fact]
    public async Task UserInfo_WhoseHandlerThrows_ComesAgainInTheNextRun()
    {
        // Arrange
        var log = new List<string>();
        var errors = new List<string>();
        var firstRun = CreateMessaging(new FakePhone(), log, failsOn: "1", errors: errors);

        // Act
        await ReceiveUserInfoAsync(firstRun, 1);
        await ReceiveUserInfoAsync(firstRun, 2);
        var inFirstRun = log.ToArray();
        await ReceiveUserInfoAsync(CreateMessaging(new FakePhone(), log), 3);

        // Assert
        inFirstRun.ShouldBe(["handler 2"]);
        errors.ShouldBe(["IPhoneMessageHandler.OnUserInfoReceivedAsync: No server"]);
        log.ShouldBe(["handler 2", "handler 1", "handler 3"]);
    }

    // It would get lost if the app ended before it handles it.
    [Fact]
    public async Task UserInfo_ThatCantBeStored_StaysInTheDataLayer()
    {
        // Arrange
        var log = new List<string>();
        var errors = new List<string>();
        var phone = new FakePhone();
        await File.WriteAllTextAsync(Path.Combine(_folder, "Watchious"), "a file where the folder has to be", TestContext.Current.CancellationToken);
        var messaging = CreateMessaging(phone, log, errors: errors);

        // Act
        await ReceiveUserInfoAsync(messaging, 1);

        // Assert
        log.ShouldBe(["handler 1"]);
        phone.DeletedDataItems.ShouldBeEmpty();
        errors.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task SendMessageWhenReachable_WaitsForThePhone_AndKeepsTheOrder()
    {
        // Arrange
        var phone = new FakePhone { IsConnected = false };
        var messaging = CreateMessaging(phone);
        using var cancellation = new CancellationTokenSource();

        // Act
        var first = messaging.SendMessageWhenReachableAsync(Numbered(1), TestContext.Current.CancellationToken);
        var second = messaging.SendMessageWhenReachableAsync(Numbered(2), cancellation.Token);
        var third = messaging.SendMessageWhenReachableAsync(Numbered(3), TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(() => second);
        await phone.IsAskedAsync();
        var whileAway = phone.SentMessages.Count;
        phone.IsConnected = true;
        messaging.OnReachabilityChanged(isReachable: true);
        await Task.WhenAll(first, third).WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        // Assert
        whileAway.ShouldBe(0);
        phone.SentMessages.Select(message => MessageJson.Decode(message.Data)!["n"]).ShouldBe(["1", "3"]);
    }

    [Fact]
    public async Task SendMessageWhenReachable_WhenTheMessageItselfIsTheProblem_Throws()
    {
        // Arrange
        var messaging = CreateMessaging(new FakePhone { SendError = "Too large" });

        // Act
        var send = () => messaging.SendMessageWhenReachableAsync(Numbered(1), TestContext.Current.CancellationToken);

        // Assert
        (await send.ShouldThrowAsync<InvalidOperationException>()).Message.ShouldBe("Too large");
    }

    [Fact]
    public async Task Reachability_AndThePhoneApp_ComeFromTheDataLayer()
    {
        // Arrange
        var messaging = CreateMessaging(new FakePhone { IsAppInstalled = true });
        var changes = new List<bool>();
        void OnReachabilityChanged(object? sender, PhoneReachabilityChangedEventArgs args) => changes.Add(args.IsReachable);
        messaging.ReachabilityChanged += OnReachabilityChanged;

        // Act
        messaging.OnReachabilityChanged(isReachable: false);
        messaging.ReachabilityChanged -= OnReachabilityChanged;
        messaging.OnReachabilityChanged(isReachable: true);

        // Assert
        changes.ShouldBe([false]);
        (await messaging.IsCompanionAppInstalledAsync()).ShouldBeTrue();
    }

    [Fact]
    public async Task Dispose_DisposesTheChannelOwner()
    {
        // Arrange
        var owner = new DisposableOwner();
        var messaging = CreateMessaging(new FakePhone(), owner: owner);

        // Act
        messaging.Dispose();

        // Assert
        owner.IsDisposed.ShouldBeTrue();
        (await messaging.IsPhoneReachableAsync()).ShouldBeTrue();
    }

    // Without log, the app has no IPhoneMessageHandler.
    private DataLayerPhoneMessaging CreateMessaging(
        FakePhone phone,
        List<string>? log = null,
        IDisposable? owner = null,
        TimeProvider? time = null,
        string? failsOn = null,
        List<string>? errors = null)
    {
        var events = errors is null
            ? TestWatchEvents.Unguarded
            : new WatchEvents((name, exception) => errors.Add($"{name}: {exception.Message}"));
        var services = new ServiceCollection();
        if (log is not null)
        {
            services.AddSingleton(new HandlerLog(log, failsOn));
            services.AddPhoneMessageHandler<LoggingHandler>();
        }

        var inbox = new PhoneInbox(services.BuildServiceProvider(), events, UserInfosPath());
        return new DataLayerPhoneMessaging(phone, inbox, events, owner, time);
    }

    private string UserInfosPath()
    {
        return Path.Combine(_folder, "Watchious", "phone-user-infos.json");
    }

    private string? ReadStoredUserInfos()
    {
        return File.Exists(UserInfosPath()) ? File.ReadAllText(UserInfosPath()) : null;
    }

    private static Task ReceiveUserInfoAsync(DataLayerPhoneMessaging messaging, int number)
    {
        var values = new Dictionary<string, string> { ["userinfo"] = $$"""{"n":{{number}}}""", ["timestamp"] = "1763700000000", ["id"] = $"{number}" };
        return messaging.OnDataItemAsync(UserInfoUri(number), $"/userinfo/1763700000000_{number}", values);
    }

    private static string UserInfoUri(int number)
    {
        return $"wear://phone/userinfo/1763700000000_{number}";
    }

    private static Dictionary<string, string> Numbered(int number)
    {
        return new Dictionary<string, string> { ["n"] = $"{number}" };
    }

    private sealed record HandlerLog(List<string> Lines, string? FailsOn);

    private sealed class LoggingHandler(HandlerLog log) : IPhoneMessageHandler
    {
        public Task OnUserInfoReceivedAsync(IReadOnlyDictionary<string, string> userInfo, CancellationToken cancellationToken)
        {
            if (userInfo["n"] == log.FailsOn)
            {
                throw new InvalidOperationException("No server");
            }

            log.Lines.Add($"handler {userInfo["n"]}");
            return Task.CompletedTask;
        }

        public Task OnMessageReceivedAsync(PhoneMessageReceivedEventArgs message, CancellationToken cancellationToken)
        {
            log.Lines.Add($"message {message.Message["n"]}");
            return Task.CompletedTask;
        }
    }

    private sealed class ManualTime : TimeProvider
    {
        public TimeSpan Now { get; set; }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
        {
            return Now.Ticks;
        }
    }

    private sealed class FakePhone : IDataLayerChannel
    {
        private readonly SemaphoreSlim _questions = new(0);
        private Func<Dictionary<string, string>, Dictionary<string, string>>? _answer;
        private DataLayerPhoneMessaging? _watch;

        public List<(string Path, byte[] Data)> SentMessages { get; } = [];

        public List<(string Path, IReadOnlyDictionary<string, string> Values)> DataItems { get; } = [];

        public List<string> DeletedDataItems { get; } = [];

        public bool IsConnected { get; set; } = true;

        public bool IsAppInstalled { get; init; }

        public string? SendError { get; init; }

        public void AnswerRequests(DataLayerPhoneMessaging watch, Func<Dictionary<string, string>, Dictionary<string, string>> answer)
        {
            _watch = watch;
            _answer = answer;
        }

        public Task<bool> IsPhoneConnectedAsync()
        {
            _questions.Release();
            return Task.FromResult(IsConnected);
        }

        // Completes when something has asked whether the phone is connected.
        public async Task IsAskedAsync()
        {
            (await _questions.WaitAsync(TimeSpan.FromSeconds(20))).ShouldBeTrue();
        }

        public Task<bool> IsPhoneAppInstalledAsync()
        {
            return Task.FromResult(IsAppInstalled);
        }

        public Task DeleteDataItemAsync(string uri)
        {
            DeletedDataItems.Add(uri);
            return Task.CompletedTask;
        }

        // Answers like the plugin's MessageReceived handler: the answer carries _replyToId.
        public Task SendMessageAsync(string path, byte[] data)
        {
            if (SendError is not null)
            {
                throw new InvalidOperationException(SendError);
            }

            SentMessages.Add((path, data));
            var request = JsonSerializer.Deserialize<Dictionary<string, string>>(data)!;
            if (_watch is not null && _answer is not null && request.TryGetValue("_requestId", out var requestId))
            {
                var answer = _answer(request);
                answer["_replyToId"] = requestId;
                _ = Task.Run(() => _watch.OnMessageAsync("phone/2", "/message", JsonSerializer.SerializeToUtf8Bytes(answer)));
            }

            return Task.CompletedTask;
        }

        public Task PutDataItemAsync(string path, IReadOnlyDictionary<string, string> values)
        {
            DataItems.Add((path, values));
            return Task.CompletedTask;
        }
    }

    private sealed class DisposableOwner : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose()
        {
            IsDisposed = true;
        }
    }
}
