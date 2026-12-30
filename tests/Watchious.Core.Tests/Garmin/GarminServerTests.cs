using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Garmin;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests.Garmin;

// A Watchious app on a Garmin watch: the C# runs in the phone's app (https://github.com/Kebechet/Watchious/issues/1).
public sealed class GarminServerTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("watchious-garmin-");
    private readonly int _port = FindFreePort();
    private readonly List<GarminPairingRequestedEventArgs> _requests = [];

    private string PairedWatchesPath => Path.Combine(_folder.FullName, "watches");

    public void Dispose()
    {
        _folder.Delete(recursive: true);
    }

    [Fact]
    public async Task Watch_ShowsThePageAsRows()
    {
        // Arrange
        await using var server = Start();
        using var watch = await PairAsync(server);

        // Act
        await watch.WaitForAsync(() => watch.Title == "Start");

        // Assert
        watch.CanGoBack.ShouldBeFalse();
        watch.Texts.ShouldBe(
        [
            "Count: 0", "Add: One more", "Off", "Sound", "Goal: Steps", "Reps: 2", "+", "−", "Steps: 6012", "Run: 7:30 5 km", "Battery: 40 %",
            "A heart", "Details", "Reset", "Fail",
        ]);
        watch.Rows.Where(row => row.Id is null).Select(row => row.Text).ShouldBe(["Count: 0", "Off", "Reps", "Steps", "Battery", "A heart"]);
        watch.Rows.Where(row => row.IsOn is not null).Select(row => (row.Text, row.IsOn)).ShouldBe([("Sound", false)]);
    }

    [Fact]
    public async Task SelectedRow_RunsItsHandlerAndAnswersWithTheNewScreen()
    {
        // Arrange
        await using var server = Start();
        using var watch = await PairAsync(server);
        await watch.WaitForAsync(() => watch.Title == "Start");

        // Act
        var hasChanged = await watch.SelectAsync("Add");
        await watch.WaitForAsync(() => watch.Rows[0].Text == "Count: 1");
        await watch.SelectAsync("Run");
        await watch.SelectAsync("Sound");
        await watch.SelectAsync("+");
        await watch.WaitForAsync(() => watch.Rows[0].Text == "Count: 11" && watch.Texts.Contains("Reps: 3"));

        // Assert
        hasChanged.ShouldBeTrue();
        watch.Rows.Single(row => row.Text == "Sound").IsOn.ShouldBe(true);
        // At the maximum of 3.
        watch.Rows.Single(row => row.Text == "+").Id.ShouldBeNull();
    }

    [Fact]
    public async Task Picker_OpensItsItemsAndCloses()
    {
        // Arrange
        await using var server = Start();
        using var watch = await PairAsync(server);
        await watch.WaitForAsync(() => watch.Title == "Start");
        var page = watch.Key;

        // Act
        await watch.SelectAsync("Goal");
        var items = watch.Rows;
        var (listKey, listTitle, canGoBack) = (watch.Key, watch.Title, watch.CanGoBack);
        await watch.GoBackAsync();
        var goalAfterBack = watch.Rows.Single(row => row.Text == "Goal").Detail;
        await watch.SelectAsync("Goal");
        await watch.SelectAsync("Calories");
        await watch.WaitForAsync(() => watch.Texts.Contains("Goal: Calories"));

        // Assert
        items.Select(item => (item.Text, item.IsOn)).ShouldBe([("Steps", true), ("Calories", false)]);
        listKey.ShouldNotBe(page);
        listTitle.ShouldBe("Goal");
        canGoBack.ShouldBeTrue();
        goalAfterBack.ShouldBe("Steps");
        watch.Key.ShouldBe(page);
    }

    [Fact]
    public async Task Back_ClosesThePage()
    {
        // Arrange
        await using var server = Start();
        using var watch = await PairAsync(server);
        await watch.WaitForAsync(() => watch.Title == "Start");

        // Act
        await watch.SelectAsync("Details");
        await watch.WaitForAsync(() => watch.Texts.Contains("All about it"));
        var canGoBack = watch.CanGoBack;
        await watch.GoBackAsync();
        await watch.WaitForAsync(() => watch.Title == "Start");

        // Assert
        canGoBack.ShouldBeTrue();
        watch.CanGoBack.ShouldBeFalse();
    }

    [Theory]
    [InlineData("Yes", "Count: 0")]
    [InlineData("No", "Count: 1")]
    [InlineData("back", "Count: 1")]
    public async Task Dialog_IsAPageWithItsButtons(string answer, string expected)
    {
        // Arrange
        await using var server = Start();
        using var watch = await PairAsync(server);
        await watch.WaitForAsync(() => watch.Title == "Start");
        await watch.SelectAsync("Add");

        // Act
        await watch.SelectAsync("Reset");
        await watch.WaitForAsync(() => watch.Title == "Reset");
        var texts = watch.Texts.ToList();
        await (answer == "back" ? watch.GoBackAsync() : watch.SelectAsync(answer));
        await watch.WaitForAsync(() => watch.Title == "Start" && watch.Rows[0].Text == expected);

        // Assert
        texts.ShouldBe(["Really?", "Yes", "No"], ignoreOrder: true);
    }

    [Fact]
    public async Task HandlerThatThrows_ShowsThatSomethingWentWrong()
    {
        // Arrange
        await using var server = Start();
        using var watch = await PairAsync(server);
        await watch.WaitForAsync(() => watch.Title == "Start");

        // Act
        await watch.SelectAsync("Fail");
        await watch.WaitForAsync(() => watch.Texts.Contains("Something went wrong"));

        // Assert
        watch.Texts.ShouldNotContain(text => text.Contains("Broken"));
        watch.Rows.Count(row => row.Id is not null).ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Crown_BecomesTwoRowsUnderItsContent()
    {
        // Arrange
        await using var server = Start();
        using var watch = await PairAsync(server);
        await watch.WaitForAsync(() => watch.Title == "Start");
        await watch.SelectAsync("Details");
        await watch.WaitForAsync(() => watch.Texts.Contains("Volume 0.7"));

        // Act
        await watch.SelectAsync("+");
        await watch.WaitForAsync(() => !watch.Texts.Contains("Volume 0.7"));

        // Assert
        watch.Texts.ShouldBe(["All about it", "Close", "Volume 0.8", "+", "−"]);
    }

    [Fact]
    public async Task RowOfAClosedPage_DoesNothing()
    {
        // Arrange
        await using var server = Start();
        using var watch = await PairAsync(server);
        await watch.WaitForAsync(() => watch.Title == "Start");
        var add = watch.Rows.Single(row => row.Text == "Add").Id;
        await watch.SelectAsync("Details");
        await watch.WaitForAsync(() => watch.Texts.Contains("All about it"));

        // Act
        await watch.AskAsync(add);
        await watch.GoBackAsync();
        await watch.WaitForAsync(() => watch.Title == "Start");

        // Assert
        watch.Rows[0].Text.ShouldBe("Count: 0");
    }

    [Fact]
    public async Task ScreenThatStaysTheSame_IsNotSentAgain()
    {
        // Arrange
        await using var server = Start(holdTime: TimeSpan.FromMilliseconds(50));
        using var watch = await PairAsync(server);
        await watch.WaitForAsync(() => watch.Title == "Start");
        while (await watch.AskAsync())
        {
        }

        var version = watch.Version;

        // Act
        var hasChanged = await watch.AskAsync();

        // Assert
        hasChanged.ShouldBeFalse();
        watch.Version.ShouldBe(version);
    }

    [Fact]
    public async Task UnknownWatch_GetsOnlyItsCodeUntilTheUserAcceptsIt()
    {
        // Arrange
        await using var server = Start();
        server.PairingRequested += OnPairingRequested;
        using var watch = new FakeGarminWatch(_port);
        using var other = new FakeGarminWatch(_port, "ffffffffffffffffffffffffffffffff");

        // Act
        await watch.AskAsync();
        await watch.AskAsync();
        var (code, rowsBefore) = (watch.Code, watch.Rows);
        var request = _requests.ShouldHaveSingleItem();
        request.Accept();
        await watch.WaitForAsync(() => watch.Title == "Start");
        await other.AskAsync();
        server.PairingRequested -= OnPairingRequested;

        // Assert
        code.ShouldBe(request.Code);
        code!.Length.ShouldBe(6);
        rowsBefore.ShouldBeEmpty();
        watch.Code.ShouldBeNull();
        other.Code.ShouldNotBeNull();
        other.Rows.ShouldBeEmpty();
    }

    [Fact]
    public async Task AcceptedWatch_StaysAccepted()
    {
        // Arrange
        await using (var server = Start())
        {
            using var watch = await PairAsync(server);
            await watch.WaitForAsync(() => watch.Title == "Start");
        }

        // Act
        await using var restarted = Start();
        using var sameWatch = new FakeGarminWatch(_port);
        await sameWatch.WaitForAsync(() => sameWatch.Title == "Start");

        // Assert
        sameWatch.Code.ShouldBeNull();
        File.ReadAllText(PairedWatchesPath).ShouldNotContain("00112233445566778899aabbccddeeff", Case.Insensitive);
    }

    [Fact]
    public async Task EachWatch_HasAnAppOfItsOwn()
    {
        // Arrange
        await using var server = Start();
        using var first = await PairAsync(server);
        using var second = await PairAsync(server, "ffffffffffffffffffffffffffffffff");
        await first.WaitForAsync(() => first.Title == "Start");
        await second.WaitForAsync(() => second.Title == "Start");

        // Act
        await first.SelectAsync("Add");
        await first.WaitForAsync(() => first.Rows[0].Text == "Count: 1");
        await second.SelectAsync("Sound");
        await second.WaitForAsync(() => second.Rows.Any(row => row.IsOn == true));

        // Assert
        second.Rows[0].Text.ShouldBe("Count: 0");
    }

    [Fact]
    public async Task SilentWatch_LosesItsPages()
    {
        // Arrange
        var disposed = new TaskCompletionSource();
        await using var server = Start(sessionTimeout: TimeSpan.FromMilliseconds(100), configureServices: services => services.AddSingleton(_ => new Closing(disposed)));
        using var watch = await PairAsync(server);
        await watch.WaitForAsync(() => watch.Title == "Start");
        await watch.SelectAsync("Add");

        // Act
        await disposed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await watch.WaitForAsync(() => watch.Rows[0].Text == "Count: 0");

        // Assert
        watch.Title.ShouldBe("Start");
    }

    [Fact]
    public async Task DisposedServer_LetsAWaitingWatchGoAndClosesItsApp()
    {
        // Arrange
        var disposed = new TaskCompletionSource();
        var started = new TaskCompletionSource();
        var server = Start(
            holdTime: TimeSpan.FromMinutes(1),
            configureServices: services => services.AddSingleton(_ => new Closing(disposed)).AddSingleton(started),
            createApp: CreateApp<EndlessPage>);
        using var watch = await PairAsync(server);
        await watch.WaitForAsync(() => watch.Rows.Count > 0);
        var waiting = watch.SelectAsync("Wait");
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // Act
        await server.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // Assert
        await Should.ThrowAsync<HttpRequestException>(() => waiting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        disposed.Task.IsCompleted.ShouldBeTrue();
    }

    // The app is still being created for a watch's first question when the server stops.
    [Fact]
    public async Task DisposedServer_ClosesTheAppThatWasJustCreated()
    {
        // Arrange
        var disposed = new TaskCompletionSource();
        var isCreating = new TaskCompletionSource();
        var canGoOn = new ManualResetEventSlim();
        var server = Start(configureServices: services =>
        {
            services.AddSingleton(_ => new Closing(disposed));
            isCreating.TrySetResult();
            canGoOn.Wait(TimeSpan.FromSeconds(10));
        });
        using var watch = await PairAsync(server);
        var asking = Record.ExceptionAsync(() => watch.AskAsync());
        await isCreating.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // Act
        var disposing = Task.Run(() => server.DisposeAsync().AsTask(), TestContext.Current.CancellationToken);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        canGoOn.Set();
        await disposing.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await asking;

        // Assert
        await disposed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("GET", "00112233445566778899aabbccddeeff", HttpStatusCode.Forbidden)]
    [InlineData("POST", "short", HttpStatusCode.Forbidden)]
    [InlineData("POST", "zz112233445566778899aabbccddeeff", HttpStatusCode.Forbidden)]
    public async Task RequestThatIsNoWatchs_GetsNothing(string method, string key, HttpStatusCode expected)
    {
        // Arrange
        await using var server = Start();
        server.PairingRequested += OnPairingRequested;
        using var watch = new FakeGarminWatch(_port, key);

        // Act
        using var response = await watch.SendAsync(new HttpMethod(method), GarminServer.Path, null);
        server.PairingRequested -= OnPairingRequested;

        // Assert
        response.StatusCode.ShouldBe(expected);
        _requests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("""{"select":"back"}""")]
    [InlineData("""{"version":"1"}""")]
    public async Task RequestThatIsNoQuestion_IsRefused(string body)
    {
        // Arrange
        await using var server = Start();
        using var watch = await PairAsync(server);

        // Act
        using var response = await watch.SendAsync(HttpMethod.Post, GarminServer.Path, body);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AppThatCannotBeCreated_IsLogged()
    {
        // Arrange
        var log = new LogEntries();
        await using var server = new GarminServer(
            () => throw new InvalidOperationException("No app"),
            new GarminServerOptions { Port = _port, PairedWatchesPath = PairedWatchesPath, Logger = log });
        server.Start();
        using var watch = await PairAsync(server);

        // Act
        using var response = await watch.SendAsync(HttpMethod.Post, GarminServer.Path, new { version = 0 });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        log.Exceptions.ShouldHaveSingleItem().Message.ShouldBe("No app");
    }

    private GarminServer Start(
        TimeSpan? holdTime = null,
        TimeSpan? sessionTimeout = null,
        Action<IServiceCollection>? configureServices = null,
        Func<WatchiousApp>? createApp = null)
    {
        var server = new GarminServer(createApp ?? CreateApp<GarminStartPage>, new GarminServerOptions
        {
            Port = _port,
            PairedWatchesPath = PairedWatchesPath,
            ConfigureServices = configureServices,
            HoldTime = holdTime ?? TimeSpan.FromSeconds(2),
            SessionTimeout = sessionTimeout ?? TimeSpan.FromMinutes(1),
        });
        server.Start();
        return server;
    }

    private async Task<FakeGarminWatch> PairAsync(GarminServer server, string key = "00112233445566778899aabbccddeeff")
    {
        var watch = new FakeGarminWatch(_port, key);
        server.PairingRequested += OnPairingRequested;
        await watch.AskAsync();
        server.PairingRequested -= OnPairingRequested;
        _requests[^1].Accept();
        return watch;
    }

    private void OnPairingRequested(object? sender, GarminPairingRequestedEventArgs args)
    {
        _requests.Add(args);
    }

    private static WatchiousApp CreateApp<TPage>()
        where TPage : IComponent
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.UseWatchiousApp<TPage>();
        builder.AddRoute<GarminDetailsPage>("/garmin-details");
        var app = builder.Build();
        // Created, so that the app disposes it.
        _ = app.Services.GetService<Closing>();
        return app;
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    // Its button's handler never ends, so the server holds the watch's question.
    private sealed class EndlessPage : ComponentBase
    {
        [Inject]
        private TaskCompletionSource Started { get; set; } = default!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Button>(0);
            builder.AddComponentParameter(1, nameof(Button.Text), "Wait");
            builder.AddComponentParameter(2, nameof(Button.OnClick), EventCallback.Factory.Create(this, WaitAsync));
            builder.CloseComponent();
        }

        private Task WaitAsync()
        {
            Started.SetResult();
            return new TaskCompletionSource().Task;
        }
    }

    private sealed class Closing(TaskCompletionSource disposed) : IDisposable
    {
        public void Dispose()
        {
            disposed.TrySetResult();
        }
    }
}
