using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// The Counter sample's Weather page, the recipe of docs/weather.md.
public class WeatherTests
{
    private readonly ManualClock _clock = new();
    private readonly MemoryPreferences _preferences = new();
    private readonly WeatherNetwork _network = new();

    [Fact]
    public async Task Page_ShowsTheWeatherWhereTheUserIs()
    {
        // Act
        await using var watch = await OpenAsync();

        // Assert
        Text(watch, "temperature").ShouldBe("-8 °C");
        Text(watch, "sky").ShouldBe("Snow");
        Text(watch, "status").ShouldBeEmpty();
    }

    [Fact]
    public async Task Request_HasTheRoughPosition_WithAPointInEveryLanguage()
    {
        // Act
        await using var watch = await OpenAsync(language: "sk");

        // Assert
        var address = _network.Requests.ShouldHaveSingleItem().Query;
        address.ShouldMatch(@"^\?latitude=\d+\.\d{1,2}&longitude=\d+\.\d{1,2}&current=");
    }

    [Theory]
    [InlineData(29, 1)]
    [InlineData(31, 2)]
    public async Task OpenedAgain_AsksOnlyWhenTheReportIsOld(int minutes, int requests)
    {
        // Arrange
        await using (await OpenAsync())
        {
            _clock.Advance(TimeSpan.FromMinutes(minutes));
        }

        // Act
        await using var watch = await OpenAsync();

        // Assert
        _network.Requests.Count.ShouldBe(requests);
        Text(watch, "temperature").ShouldBe("-8 °C");
    }

    [Fact]
    public async Task BackInTheApp_AsksAgainWhenTheReportIsOld()
    {
        // Arrange
        await using var watch = await OpenAsync();
        watch.Device.AppState = AppState.Background;
        _clock.Advance(TimeSpan.FromHours(2));
        _network.Answer = WeatherNetwork.AnswerWith(temperature: 3.6, weatherCode: 0);

        // Act
        watch.Device.AppState = AppState.Active;
        await watch.WaitForAsync<Label>("4 °C", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Text(watch, "sky").ShouldBe("Clear");
    }

    [Fact]
    public async Task NoConnection_KeepsTheOldReport()
    {
        // Arrange
        await using (await OpenAsync())
        {
            _clock.Advance(TimeSpan.FromHours(2));
        }

        _network.Failure = new HttpRequestException("No such host is known.");

        // Act
        await using var watch = await OpenAsync();

        // Assert
        Text(watch, "temperature").ShouldBe("-8 °C");
        Text(watch, "status").ShouldBe("No connection to the weather service. Try again later.");
    }

    [Fact]
    public async Task SlowConnection_IsSaid()
    {
        // Arrange
        _network.Failure = new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout.", new TimeoutException());

        // Act
        await using var watch = await OpenAsync();

        // Assert
        Text(watch, "status").ShouldBe("The connection is too slow. Try again later.");
    }

    [Fact]
    public async Task AnswerThatIsNoWeather_IsAnError()
    {
        // Arrange
        _network.Answer = "<html>Sign in to the hotel's Wi-Fi</html>";

        // Act
        await using var watch = await OpenAsync();

        // Assert
        Text(watch, "status").ShouldBe("No connection to the weather service. Try again later.");
    }

    [Fact]
    public async Task LocationNotAllowed_AsksForNoWeather()
    {
        // Act
        await using var watch = await OpenAsync(new TestDevice { PermissionAnswer = PermissionStatus.Denied });

        // Assert
        Text(watch, "status").ShouldBe("Allow the location in the settings to see the weather where you are.");
        _network.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task FirstTime_ShowsPlaceholdersUntilTheWeatherIsThere()
    {
        // Arrange
        await using var watch = await OpenAsync(new TestDevice { IsPositionFound = false });
        var loading = watch.Find<Label>("Cloudy");

        // Act
        var wasPlaceholder = loading.IsPlaceholder;
        _clock.Advance(TimeSpan.FromSeconds(20));
        await watch.WaitForAsync<Label>("The watch doesn't know where it is.", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        wasPlaceholder.ShouldBeTrue();
        loading.IsShown.ShouldBeFalse();
    }

    [Fact]
    public async Task PositionNotFound_IsSaid()
    {
        // Act
        await using var watch = await OpenAsync(new TestDevice { IsPositionFound = false });
        _clock.Advance(TimeSpan.FromSeconds(20));
        await watch.WaitForAsync<Label>("The watch doesn't know where it is.", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        _network.Requests.ShouldBeEmpty();
    }

    private static string Text(TestWatch watch, string automationId)
    {
        return watch.Find<Label>(automationId: automationId).Text;
    }

    private Task<TestWatch> OpenAsync(TestDevice? device = null, string language = "en-US")
    {
        return TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions
        {
            Route = "/weather",
            Language = language,
            Device = device ?? new TestDevice(),
            ConfigureServices = services => services
                .AddSingleton(new HttpClient(_network))
                .AddSingleton<IPreferences>(_preferences)
                .AddSingleton<TimeProvider>(_clock),
        });
    }
}
