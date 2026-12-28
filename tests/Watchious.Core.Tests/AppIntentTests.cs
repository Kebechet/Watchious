using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.AppIntents;
using Watchious.Essentials;
using Watchious.Hosting;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class AppIntentTests : IAsyncDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    private readonly List<string> _failures = [];
    private readonly List<ServiceProvider> _providers = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var provider in _providers)
        {
            await provider.DisposeAsync();
        }
    }

    [Fact]
    public async Task Perform_AnswersWithWhatTheIntentSays()
    {
        // Arrange
        var runner = CreateRunner(services => services.AddSingleton(new Drinks()), new AppIntentRegistration("drink", Create<Drink>));

        // Act
        var first = await PerformAsync(runner, "drink");
        var second = await PerformAsync(runner, "drink");

        // Assert
        first.ShouldBe(new AppIntentAnswer("1 glass"));
        second.ShouldBe(new AppIntentAnswer("2 glasses"));
        _failures.ShouldBeEmpty();
    }

    [Fact]
    public async Task Perform_GivesEachRunItsOwnScope_AndEndsItAfterwards()
    {
        // Arrange
        var log = new List<string>();
        var runner = CreateRunner(
            services => services.AddScoped(_ => new Session(log)),
            new AppIntentRegistration("session", services => new Work(_ =>
            {
                services.GetRequiredService<Session>().Use();
                return Task.FromResult(new AppIntentResult());
            })));

        // Act
        await PerformAsync(runner, "session");
        await PerformAsync(runner, "session");

        // Assert
        log.ShouldBe(["used", "disposed", "used", "disposed"]);
    }

    [Fact]
    public async Task Perform_DoesNotRunOnTheThreadThatDrawsThePages()
    {
        // Arrange
        int? thread = null;
        var runner = CreateRunner(intent: _ =>
        {
            thread = Environment.CurrentManagedThreadId;
            return Task.FromResult(new AppIntentResult());
        });
        using var isRunning = new ManualResetEventSlim();
        var caller = 0;

        // Act
        var watch = new Thread(() =>
        {
            caller = Environment.CurrentManagedThreadId;
            runner.PerformAsync("work", CancellationToken.None).ContinueWith(_ => isRunning.Set(), TaskScheduler.Default);
            isRunning.Wait(Limit);
        });
        watch.Start();
        watch.Join(Limit).ShouldBeTrue();

        // Assert
        thread.ShouldNotBeNull();
        thread.ShouldNotBe(caller);
    }

    [Fact]
    public async Task Perform_WithAnAppIntentException_TellsTheUserItsMessage()
    {
        // Arrange
        var runner = CreateRunner(intent: _ => throw new AppIntentException("There is no water left."));

        // Act
        var answer = await PerformAsync(runner, "work");

        // Assert
        answer.ShouldBe(new AppIntentAnswer(Error: "There is no water left."));
        _failures.ShouldBeEmpty();
    }

    [Fact]
    public async Task Perform_WithAMistakeOfTheApp_ReportsIt_AndTellsTheUserNoDetails()
    {
        // Arrange
        var runner = CreateRunner(intent: _ => throw new FormatException("row 7"));

        // Act
        var answer = await PerformAsync(runner, "work");

        // Assert
        answer.ShouldBe(new AppIntentAnswer(Error: "Something went wrong"));
        _failures.ShouldBe(["the app intent work: row 7"]);
    }

    [Fact]
    public async Task Perform_ThatTheWatchGivesUp_IsCancelled()
    {
        // Arrange
        var isWorking = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var runner = CreateRunner(intent: async cancellationToken =>
        {
            isWorking.SetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new AppIntentResult();
        });
        using var watch = new CancellationTokenSource();

        // Act
        var perform = runner.PerformAsync("work", watch.Token);
        await isWorking.Task.WaitAsync(Limit, TestContext.Current.CancellationToken);
        await watch.CancelAsync();
        var answer = await perform.WaitAsync(Limit, TestContext.Current.CancellationToken);

        // Assert
        answer.ShouldBe(new AppIntentAnswer(IsCancelled: true));
        _failures.ShouldBeEmpty();
    }

    [Fact]
    public async Task Perform_WithACancelledRequestOfItsOwn_IsAMistakeOfTheApp()
    {
        // Arrange
        var runner = CreateRunner(intent: _ => throw new TaskCanceledException("timeout"));

        // Act
        var answer = await PerformAsync(runner, "work");

        // Assert
        answer.Error.ShouldBe("Something went wrong");
        answer.IsCancelled.ShouldBeFalse();
        _failures.ShouldBe(["the app intent work: timeout"]);
    }

    [Theory]
    [InlineData(true, "/run", null)]
    [InlineData(false, null, "the app intent work: The app intent \"work\" wants to open the page /run, and doesn't open the app. Give its <WatchiousAppIntent> OpensApp=\"true\".")]
    public async Task Perform_WithARoute_OpensItOnlyWhenTheIntentOpensTheApp(bool opensApp, string? route, string? failure)
    {
        // Arrange
        var runner = CreateRunner(
            declarations: [new AppIntentDeclaration("work", opensApp)],
            intent: _ => Task.FromResult(new AppIntentResult { Route = "/run" }));

        // Act
        var answer = await PerformAsync(runner, "work");

        // Assert
        answer.Route.ShouldBe(route);
        _failures.ShouldBe(failure is null ? [] : [failure]);
    }

    [Fact]
    public async Task Perform_WithAnIdThatTheAppDoesNotHave_SaysWhatToCall()
    {
        // Arrange
        var runner = CreateRunner(intent: _ => Task.FromResult(new AppIntentResult()));

        // Act
        var answer = await PerformAsync(runner, "other");

        // Assert
        answer.Error.ShouldBe("Something went wrong");
        _failures.ShouldHaveSingleItem().ShouldContain("Call builder.AddAppIntent<...>(\"other\").");
    }

    [Fact]
    public async Task Start_WithoutTheClassOfAnIntentOfTheProject_SaysWhichIsMissing()
    {
        // Arrange
        var system = new FakeSystem();
        var runner = CreateRunner(
            declarations: [new AppIntentDeclaration("work", false), new AppIntentDeclaration("start_run", true)],
            system: system,
            intent: _ => Task.FromResult(new AppIntentResult()));

        // Act
        var start = () => runner.StartAsync(CancellationToken.None);

        // Assert
        (await start.ShouldThrowAsync<InvalidOperationException>()).Message.ShouldContain("Call builder.AddAppIntent<...>(\"start_run\").");
        system.Perform.ShouldBeNull();
    }

    [Fact]
    public async Task Start_LetsTheWatchRunTheIntents()
    {
        // Arrange
        var system = new FakeSystem();
        var runner = CreateRunner(system: system, intent: _ => Task.FromResult(new AppIntentResult("Done")));

        // Act
        await runner.StartAsync(TestContext.Current.CancellationToken);
        var answer = await system.Perform.ShouldNotBeNull()("work", TestContext.Current.CancellationToken);

        // Assert
        answer.Dialog.ShouldBe("Done");
    }

    [Fact]
    public async Task SetNextAction_TellsTheWatch()
    {
        // Arrange
        var system = new FakeSystem();
        IActionButton button = CreateRunner(Nothing, [new AppIntentDeclaration("work", OpensApp: true, StartsWorkout: true)], system);

        // Act
        await button.SetNextActionAsync("work", TestContext.Current.CancellationToken);

        // Assert
        system.NextActions.ShouldBe(["work"]);
        _failures.ShouldBeEmpty();
    }

    [Fact]
    public async Task SetNextAction_ThatTheWatchRefuses_IsInTheLog()
    {
        // Arrange
        var log = new RecordingLoggerProvider();
        var services = CreateServices(
            services => services.AddLogging(logging => logging.AddProvider(log)), new AppIntentRegistration("work", _ => new Work(Nothing)));
        var button = new AppIntentRunner(services, null, new FakeSystem { Refusal = "Not now." });

        // Act
        await button.SetNextActionAsync("work", TestContext.Current.CancellationToken);

        // Assert
        log.Entries.ShouldHaveSingleItem().Message.ShouldContain("The Action button can't do work next: Not now.");
    }

    [Fact]
    public async Task SetNextAction_WhereNobodyRunsIntents_DoesNothing()
    {
        // Arrange
        var button = CreateRunner(Nothing);

        // Act
        await button.SetNextActionAsync("work", TestContext.Current.CancellationToken);

        // Assert
        _failures.ShouldBeEmpty();
    }

    [Fact]
    public async Task SetNextAction_WithAnIntentThatTheAppDoesNotHave_Throws()
    {
        // Arrange
        var system = new FakeSystem();
        var button = CreateRunner(Nothing, system: system);

        // Act
        var set = () => button.SetNextActionAsync("other", TestContext.Current.CancellationToken);

        // Assert
        (await set.ShouldThrowAsync<ArgumentException>()).Message.ShouldContain("The app has no app intent \"other\".");
        system.NextActions.ShouldBeEmpty();
    }

    [Fact]
    public async Task SetNextAction_WithoutAWorkoutForTheButton_SaysWhatTheProjectNeeds()
    {
        // Arrange
        var system = new FakeSystem();
        var button = CreateRunner(Nothing, [new AppIntentDeclaration("work", OpensApp: true)], system);

        // Act
        var set = () => button.SetNextActionAsync("work", TestContext.Current.CancellationToken);

        // Assert
        (await set.ShouldThrowAsync<InvalidOperationException>()).Message.ShouldContain("ActionButton=\"StartWorkout\"");
        system.NextActions.ShouldBeEmpty();
    }

    [Fact]
    public async Task SetNextAction_ThatIsCancelled_StopsWaitingForTheWatch()
    {
        // Arrange
        var system = new FakeSystem { Answer = new TaskCompletionSource<string?>().Task };
        var button = CreateRunner(Nothing, system: system);
        using var cancellation = new CancellationTokenSource();

        // Act
        var set = button.SetNextActionAsync("work", cancellation.Token);
        await cancellation.CancelAsync();

        // Assert
        await Should.ThrowAsync<OperationCanceledException>(() => set.WaitAsync(Limit, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task SetNextAction_InThePreview_IsInTheLogOfAnAppleWatch(bool isAppleWatch, int messages)
    {
        // Arrange
        var log = new RecordingLoggerProvider();
        var shortcuts = new SimulatedShortcuts(new PreviewWatch(isAppleWatch ? PreviewPlatform.watchOS : PreviewPlatform.WearOS));
        var button = CreateRunner(
            services =>
            {
                services.AddLogging(logging => logging.AddProvider(log));
                services.AddSingleton<ISimulatedWatch>(new FakeSimulatedWatch { IsAppleWatch = isAppleWatch });
            },
            services => new SimulatedAppIntents(services, shortcuts),
            new AppIntentRegistration("work", _ => new Work(Nothing)));

        // Act
        await button.SetNextActionAsync("work", TestContext.Current.CancellationToken);

        // Assert
        log.Entries.Count(entry => entry.Message.Contains("The Action button of an Apple Watch Ultra does work next", StringComparison.Ordinal)).ShouldBe(messages);
    }

    [Fact]
    public void AddAppIntent_WithAnIdTwice_Throws()
    {
        // Arrange
        var builder = WatchiousApp.CreateBuilder();
        builder.AddAppIntent<Drink>("drink");

        // Act
        var add = () => builder.AddAppIntent<Drink>("drink");

        // Assert
        add.ShouldThrow<ArgumentException>().Message.ShouldContain("two app intents with the id \"drink\"");
    }

    [Fact]
    public void AddAppIntent_CreatesTheClassWithTheAppsServices_AnewEachTime()
    {
        // Arrange
        var builder = WatchiousApp.CreateBuilder();
        builder.Services.AddSingleton(new Drinks());

        // Act
        builder.AddAppIntent<Drink>("drink").AddAppIntent<Drink>("drink_again");

        // Assert
        using var services = builder.Services.BuildServiceProvider();
        var registrations = services.GetServices<AppIntentRegistration>().ToList();
        registrations.Select(registration => registration.Id).ShouldBe(["drink", "drink_again"]);
        var first = registrations[0].Create(services).ShouldBeOfType<Drink>();
        registrations[1].Create(services).ShouldBeOfType<Drink>().ShouldNotBeSameAs(first);
        var runner = services.GetServices<Microsoft.Extensions.Hosting.IHostedService>().OfType<AppIntentRunner>().ShouldHaveSingleItem();
        services.GetServices<IActionButton>().ShouldHaveSingleItem().ShouldBeSameAs(runner);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("start_run:true:StartWorkout,add_water:false:,hold:false:PauseWorkout", "start_run True True, add_water False False, hold False False")]
    public void Declarations_AreThoseOfTheBuild(string? text, string? expected)
    {
        // Act
        var declarations = AppIntentDeclaration.Read(text);

        // Assert
        (declarations is null ? null : string.Join(", ", declarations.Select(declaration => $"{declaration.Id} {declaration.OpensApp} {declaration.StartsWorkout}"))).ShouldBe(expected);
    }

    // AppIntents.swift reads these names, and leaves out what isn't there.
    [Fact]
    public void Answer_ForTheAppleWatch_HasOnlyWhatThereIs()
    {
        // Act
        string[] answers =
        [
            new AppIntentAnswer("Started, \"5 km\"", "/run").ToJson(),
            new AppIntentAnswer(Error: "No").ToJson(),
            new AppIntentAnswer(IsCancelled: true).ToJson(),
            new AppIntentAnswer().ToJson(),
        ];

        // Assert
        var swift = File.ReadAllText(Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.AppIntents", "watchOS", "AppIntents.swift"));
        answers.Select(Read).ShouldBe(["dialog=Started, \"5 km\" route=/run", "error=No", "isCancelled=True", ""]);
        foreach (var name in new[] { "dialog: String?", "route: String?", "error: String?", "isCancelled: Bool?" })
        {
            swift.ShouldContain($"    var {name}");
        }

        static string Read(string json)
        {
            var properties = JsonDocument.Parse(json).RootElement.EnumerateObject();
            return string.Join(' ', properties.Where(property => property.Value.ValueKind is not (JsonValueKind.Null or JsonValueKind.False))
                .Select(property => $"{property.Name}={property.Value}"));
        }
    }

    [Fact]
    public async Task Preview_OfAnAppleWatch_HasThemOnThePage_AndShowsTheAnswer()
    {
        // Arrange
        var sent = new List<string>();
        var watch = new PreviewWatch(PreviewPlatform.watchOS);
        watch.PageMessage += OnPageMessage;
        var shortcuts = new SimulatedShortcuts(watch);
        var runner = CreatePreviewRunner(shortcuts, isAppleWatch: true);

        // Act
        await runner.StartAsync(TestContext.Current.CancellationToken);
        shortcuts.ShowAgain();
        await shortcuts.PerformAsync("work");
        watch.PageMessage -= OnPageMessage;

        // Assert
        sent.ShouldBe(
        [
            """{"appIntents":["work"]}""",
            """{"appIntents":["work"]}""",
            """{"appIntentAnswer":{"dialog":"Done","route":"/run","error":null}}""",
        ]);

        void OnPageMessage(byte[] json)
        {
            sent.Add(Encoding.UTF8.GetString(json));
        }
    }

    [Fact]
    public async Task Preview_OfAWearOSWatch_HasNone()
    {
        // Arrange
        var sent = 0;
        var watch = new PreviewWatch(PreviewPlatform.WearOS);
        watch.PageMessage += OnPageMessage;
        var shortcuts = new SimulatedShortcuts(watch);
        var runner = CreatePreviewRunner(shortcuts, isAppleWatch: false);

        // Act
        await runner.StartAsync(TestContext.Current.CancellationToken);
        shortcuts.ShowAgain();
        await shortcuts.PerformAsync("work");
        watch.PageMessage -= OnPageMessage;

        // Assert
        sent.ShouldBe(0);

        void OnPageMessage(byte[] json)
        {
            sent++;
        }
    }

    [Fact]
    public void PageMessage_WithAnAppIntent_IsRead()
    {
        // Act
        var message = ClientMessage.Parse("""{"appIntent":"start_run"}"""u8);

        // Assert
        message.ShouldNotBeNull();
        message.Value.Kind.ShouldBe(ClientMessageKind.AppIntent);
        message.Value.Value.ShouldBe("start_run");
    }

    private AppIntentRunner CreatePreviewRunner(SimulatedShortcuts shortcuts, bool isAppleWatch)
    {
        return CreateRunner(
            services => services.AddSingleton<ISimulatedWatch>(new FakeSimulatedWatch { IsAppleWatch = isAppleWatch }),
            services => new SimulatedAppIntents(services, shortcuts),
            new AppIntentRegistration("work", _ => new Work(_ => Task.FromResult(new AppIntentResult("Done") { Route = "/run" }))));
    }

    private AppIntentRunner CreateRunner(
        Func<CancellationToken, Task<AppIntentResult>> intent, IReadOnlyList<AppIntentDeclaration>? declarations = null, IAppIntentSystem? system = null)
    {
        return new AppIntentRunner(CreateServices(null, new AppIntentRegistration("work", _ => new Work(intent))), declarations, system);
    }

    private AppIntentRunner CreateRunner(Action<IServiceCollection> configure, params AppIntentRegistration[] registrations)
    {
        return CreateRunner(configure, _ => null, registrations);
    }

    private AppIntentRunner CreateRunner(
        Action<IServiceCollection> configure, Func<IServiceProvider, IAppIntentSystem?> createSystem, params AppIntentRegistration[] registrations)
    {
        var services = CreateServices(configure, registrations);
        return new AppIntentRunner(services, null, createSystem(services));
    }

    private ServiceProvider CreateServices(Action<IServiceCollection>? configure, params AppIntentRegistration[] registrations)
    {
        var services = new ServiceCollection();
        services.AddSingleton(new WatchEvents((name, exception) => _failures.Add($"{name}: {exception.Message}")));
        services.AddSingleton(new WatchiousTexts());
        registrations.ToList().ForEach(registration => services.AddSingleton(registration));
        configure?.Invoke(services);
        var provider = services.BuildServiceProvider(validateScopes: true);
        _providers.Add(provider);
        return provider;
    }

    private static Task<AppIntentAnswer> PerformAsync(AppIntentRunner runner, string id)
    {
        return runner.PerformAsync(id, TestContext.Current.CancellationToken).WaitAsync(Limit, TestContext.Current.CancellationToken);
    }

    private static Task<AppIntentResult> Nothing(CancellationToken cancellationToken)
    {
        return Task.FromResult(new AppIntentResult());
    }

    private static TIntent Create<TIntent>(IServiceProvider services)
    {
        return ActivatorUtilities.CreateInstance<TIntent>(services);
    }

    private sealed class Drinks
    {
        public int Count { get; set; }
    }

    private sealed class Drink(Drinks drinks) : IAppIntent
    {
        public Task<AppIntentResult> PerformAsync(CancellationToken cancellationToken)
        {
            drinks.Count++;
            return Task.FromResult(new AppIntentResult(drinks.Count == 1 ? "1 glass" : $"{drinks.Count} glasses"));
        }
    }

    private sealed class Work(Func<CancellationToken, Task<AppIntentResult>> perform) : IAppIntent
    {
        public Task<AppIntentResult> PerformAsync(CancellationToken cancellationToken)
        {
            return perform(cancellationToken);
        }
    }

    private sealed class Session(List<string> log) : IDisposable
    {
        public void Use()
        {
            log.Add("used");
        }

        public void Dispose()
        {
            log.Add("disposed");
        }
    }

    private sealed class FakeSystem : IAppIntentSystem
    {
        public Func<string, CancellationToken, Task<AppIntentAnswer>>? Perform { get; private set; }

        public void Start(Func<string, CancellationToken, Task<AppIntentAnswer>> perform)
        {
            Perform = perform;
        }

        public List<string> NextActions { get; } = [];

        public string? Refusal { get; init; }

        public Task<string?>? Answer { get; init; }

        public Task<string?> SetNextActionAsync(string id)
        {
            NextActions.Add(id);
            return Answer ?? Task.FromResult(Refusal);
        }
    }
}
