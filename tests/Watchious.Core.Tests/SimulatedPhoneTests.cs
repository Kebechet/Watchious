using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.Messaging;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

// The phone beside the preview's and live mode's watch.
public sealed class SimulatedPhoneTests : IDisposable
{
    private const string Script = """
        {
          // The phone app's settings.
          "applicationContext": { "units": "km", "goal": 10000 },
          "answers": [
            { "when": { "question": "How are you?" }, "reply": { "answer": "Fine", "payload": { "id": 7 } } },
            { "when": { "text": "Hello" }, "reply": { "text": "Hello, watch" } },
          ],
        }
        """;

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-phone").FullName;
    private readonly List<ServiceProvider> _providers = [];
    // What the page shows, such as "Watch message {"text":"Hello"}".
    private readonly ConcurrentQueue<string> _shown = new();

    public void Dispose()
    {
        _providers.ForEach(provider => provider.Dispose());
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData(nameof(PreviewPlatform.WearOS))]
    [InlineData(nameof(PreviewPlatform.watchOS))]
    public async Task Question_GetsTheScriptsReply_OrItsOwnValues(string platform)
    {
        // Arrange
        var phone = CreateMessaging(CreateWatch(platform, Script));

        // Act
        var answer = await phone.SendMessageWithReplyAsync(new Dictionary<string, string> { ["question"] = "How are you?" });
        var repeated = await phone.SendMessageWithReplyAsync(new Dictionary<string, string> { ["question"] = "And you?" });

        // Assert
        answer["answer"].ShouldBe("Fine");
        answer["payload"].ShouldBe("""{ "id": 7 }""");
        repeated.ShouldBe(new Dictionary<string, string> { ["question"] = "And you?" });
        _shown.ShouldContain("""Watch question {"question":"And you?"}""");
        _shown.ShouldContain("""Phone answer {"question":"And you?"}""");
    }

    [Fact]
    public async Task Message_IsAnsweredOnlyWhenTheScriptSaysSo()
    {
        // Arrange
        var phone = CreateMessaging(CreateWatch(nameof(PreviewPlatform.WearOS), Script));
        var received = new TaskCompletionSource<PhoneMessageReceivedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        phone.MessageReceived += (_, message) => received.TrySetResult(message);

        // Act
        await phone.SendMessageAsync(new Dictionary<string, string> { ["text"] = "Something else" });
        await phone.SendMessageAsync(new Dictionary<string, string> { ["text"] = "Hello" });
        var message = await Wait(received);

        // Assert
        message.Message.ShouldBe(new Dictionary<string, string> { ["text"] = "Hello, watch" });
        message.ExpectsReply.ShouldBeFalse();
        _shown.Count(line => line.StartsWith("Phone message", StringComparison.Ordinal)).ShouldBe(1);
    }

    [Fact]
    public void ApplicationContext_OfTheScript_IsThereFromTheStart_AlsoWithoutThePhone()
    {
        // Act
        var phone = CreateMessaging(CreateWatch(nameof(PreviewPlatform.WearOS), Script, new() { IsPhoneInReach = false }));

        // Assert
        phone.ReceivedApplicationContext.ShouldBe(new Dictionary<string, string> { ["units"] = "km", ["goal"] = "10000" });
    }

    [Theory]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{ "answers": {} }""")]
    [InlineData("""{ "answers": [{ "when": {} }] }""")]
    [InlineData("""{ "applicationContext": "km" }""")]
    public async Task Script_WithAMistake_IsReported_AndThePhoneRepeatsQuestions(string script)
    {
        // Arrange
        using var log = new RecordingLoggerProvider();
        var phone = CreateMessaging(CreateWatch(nameof(PreviewPlatform.WearOS), script), log: log);

        // Act
        var answer = await phone.SendMessageWithReplyAsync(new Dictionary<string, string> { ["question"] = "Still there?" });

        // Assert
        answer["question"].ShouldBe("Still there?");
        log.Entries.ShouldContain(entry => entry.Level == LogLevel.Warning && entry.Message.Contains("phone.json"));
    }

    // An Apple Watch reaches the phone's app, a Wear OS watch the phone.
    [Theory]
    [InlineData(nameof(PreviewPlatform.WearOS), false, true, false)]
    [InlineData(nameof(PreviewPlatform.WearOS), true, false, true)]
    [InlineData(nameof(PreviewPlatform.watchOS), true, false, false)]
    public async Task Phone_OutOfReach_OrWithoutTheApp_IsAsOnTheWatch(string platform, bool isInReach, bool isAppInstalled, bool isReachable)
    {
        // Arrange
        var settings = new PreviewSettings { IsPhoneInReach = isInReach, IsPhoneAppInstalled = isAppInstalled };
        var phone = CreateMessaging(CreateWatch(platform, Script, settings));
        var question = new Dictionary<string, string> { ["question"] = "How are you?" };

        // Act
        var exception = await Record.ExceptionAsync(() => phone.SendMessageWithReplyAsync(question, TimeSpan.FromMilliseconds(100)));

        // Assert
        (await phone.IsPhoneReachableAsync()).ShouldBe(isReachable);
        (await phone.IsCompanionAppInstalledAsync()).ShouldBe(isAppInstalled);
        exception.ShouldBeOfType(isReachable ? typeof(TimeoutException) : typeof(InvalidOperationException));
    }

    [Fact]
    public async Task WhatIsTransferred_WaitsUntilThePhoneIsInReach()
    {
        // Arrange
        var watch = CreateWatch(nameof(PreviewPlatform.WearOS), null, new() { IsPhoneInReach = false });
        var phone = CreateMessaging(watch);
        var changes = new List<bool>();
        phone.ReachabilityChanged += (_, change) => changes.Add(change.IsReachable);
        var file = Path.Combine(_folder, "run.fit");
        await File.WriteAllBytesAsync(file, new byte[12], TestContext.Current.CancellationToken);

        // Act
        await phone.UpdateApplicationContextAsync(new Dictionary<string, string> { ["page"] = "1" });
        await phone.UpdateApplicationContextAsync(new Dictionary<string, string> { ["page"] = "2" });
        await phone.TransferUserInfoAsync(new Dictionary<string, string> { ["workout"] = "1" });
        await phone.TransferUserInfoAsync(new Dictionary<string, string> { ["workout"] = "2" });
        await phone.TransferFileAsync(file, new Dictionary<string, string> { ["from"] = "watch" });
        var cancelled = await phone.TransferFileAsync(file);
        cancelled.Cancel();
        var waiting = _shown.ToList();
        _shown.Clear();
        watch.Settings = watch.Settings with { IsPhoneInReach = true };

        // Assert
        waiting.Count.ShouldBe(6);
        waiting.ShouldAllBe(line => line.EndsWith("waits for the phone)", StringComparison.Ordinal));
        _shown.ShouldBe(
        [
            """Watch applicationContext {"page":"2"}""",
            """Watch userInfo {"workout":"1"}""",
            """Watch userInfo {"workout":"2"}""",
            """Watch file {"from":"watch"} (run.fit, 12 bytes)""",
        ]);
        changes.ShouldBe([true]);
    }

    [Fact]
    public async Task Page_SendsWhatThePhoneAppWould()
    {
        // Arrange
        var log = new HandlerLog();
        var watch = CreateWatch(nameof(PreviewPlatform.WearOS), null);
        var phone = CreateMessaging(watch, services => services.AddSingleton<IPhoneMessageHandler>(log));
        var page = _providers.Single().GetRequiredService<SimulatedPhone>();
        var context = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        phone.ApplicationContextChanged += (_, _) => context.TrySetResult(phone.ReceivedApplicationContext["units"]);

        // Act
        page.Send(PhoneDelivery.Question, """{ "question": "How far?" }""");
        page.Send(PhoneDelivery.ApplicationContext, """{ "units": "miles" }""");
        page.Send(PhoneDelivery.UserInfo, """{ "plan": 3 }""");
        page.Send(PhoneDelivery.Message, "Hello");
        watch.Settings = watch.Settings with { IsPhoneInReach = false };
        page.Send(PhoneDelivery.Message, "{}");

        // Assert
        (await Wait(context)).ShouldBe("miles");
        (await Wait(log.UserInfo))["plan"].ShouldBe("3");
        (await Wait(log.Message)).Message.ShouldBe(new Dictionary<string, string> { ["question"] = "How far?" });
        _shown.ShouldContain("Phone message Hello (not sent, as it isn't a JSON object)");
        _shown.ShouldContain("Phone message {} (not sent, as the watch is out of reach)");
    }

    [Fact]
    public async Task Page_ShowsTheWatchsAnswer()
    {
        // Arrange
        var phone = CreateMessaging(CreateWatch(nameof(PreviewPlatform.WearOS), null));
        var answered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        phone.MessageReceived += async (_, message) =>
        {
            await message.ReplyAsync(new Dictionary<string, string> { ["answer"] = "5 km" });
            answered.TrySetResult(true);
        };

        // Act
        _providers.Single().GetRequiredService<SimulatedPhone>().Send(PhoneDelivery.Question, """{ "question": "How far?" }""");
        await Wait(answered);

        // Assert
        _shown.Last().ShouldBe("""Watch answer {"answer":"5 km"}""");
    }

    [Fact]
    public async Task Phone_OfAnAppThatIsGone_IsSilent()
    {
        // Arrange
        var watch = CreateWatch(nameof(PreviewPlatform.WearOS), null);
        var phone = CreateMessaging(watch);
        var changes = 0;
        phone.ReachabilityChanged += (_, _) => changes++;
        var page = _providers.Single().GetRequiredService<SimulatedPhone>();

        // Act
        await _providers.Single().DisposeAsync();
        watch.Settings = watch.Settings with { IsPhoneInReach = false };
        page.Send(PhoneDelivery.Message, "{}");

        // Assert
        changes.ShouldBe(0);
        _shown.ShouldBe(["Phone message {} (not sent, as the app has no AddPhoneMessaging())"]);
    }

    private static Task<T> Wait<T>(TaskCompletionSource<T> result)
    {
        return result.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    private PreviewWatch CreateWatch(string platform, string? script, PreviewSettings? settings = null)
    {
        if (script is not null)
        {
            File.WriteAllText(Path.Combine(_folder, "phone.json"), script);
        }

        var watch = new PreviewWatch(Enum.Parse<PreviewPlatform>(platform)) { Settings = settings ?? new(), SimulationDirectory = _folder };
        watch.PageMessage += OnPageMessage;
        return watch;
    }

    private void OnPageMessage(byte[] json)
    {
        using var document = JsonDocument.Parse(Encoding.UTF8.GetString(json));
        var phone = document.RootElement.GetProperty("phone");
        var sender = phone.GetProperty("isFromWatch").GetBoolean() ? "Watch" : "Phone";
        var note = phone.GetProperty("note").GetString();
        _shown.Enqueue($"{sender} {phone.GetProperty("kind").GetString()} {phone.GetProperty("values").GetString()}{(note is null ? "" : $" ({note})")}");
    }

    private IPhoneMessaging CreateMessaging(PreviewWatch watch, Action<IServiceCollection>? configure = null, ILoggerProvider? log = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(TestWatchEvents.Unguarded);
        PreviewEssentials.AddTo(services, watch);
        services.AddLogging(logging =>
        {
            logging.ClearProviders();
            if (log is not null)
            {
                logging.AddProvider(log);
            }
        });
        // Its own, so that the tests don't share an inbox.
        services.AddSingleton<IFileSystem>(new FolderFileSystem(_folder));
        services.AddPhoneMessaging();
        configure?.Invoke(services);
        var provider = services.BuildServiceProvider();
        _providers.Add(provider);
        return provider.GetRequiredService<IPhoneMessaging>();
    }

    private sealed class FolderFileSystem(string folder) : IFileSystem
    {
        public string CacheDirectory => folder;

        public string AppDataDirectory => folder;

        public Task<Stream> OpenAppPackageFileAsync(string filename)
        {
            throw new FileNotFoundException(null, filename);
        }

        public Task<bool> AppPackageFileExistsAsync(string filename)
        {
            return Task.FromResult(false);
        }
    }

    private sealed class HandlerLog : IPhoneMessageHandler
    {
        public TaskCompletionSource<PhoneMessageReceivedEventArgs> Message { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<IReadOnlyDictionary<string, string>> UserInfo { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task OnMessageReceivedAsync(PhoneMessageReceivedEventArgs message, CancellationToken cancellationToken)
        {
            Message.TrySetResult(message);
            return Task.CompletedTask;
        }

        public Task OnUserInfoReceivedAsync(IReadOnlyDictionary<string, string> userInfo, CancellationToken cancellationToken)
        {
            UserInfo.TrySetResult(userInfo);
            return Task.CompletedTask;
        }
    }
}
