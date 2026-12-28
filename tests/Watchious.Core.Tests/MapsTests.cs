using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Essentials;
using Watchious.Maps;
using Watchious.Navigation;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class MapsTests
{
    private static readonly DateTimeOffset Noon = new(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);
    private static readonly Location Berlin = new(52.5200, 13.4050, Noon);
    private static readonly Location Paris = new(48.8566, 2.3522, Noon);

    [Fact]
    public void CalculateDistance_BetweenTwoTowns_IsTheWayOfACrow()
    {
        // Act
        var kilometers = Berlin.CalculateDistance(Paris, DistanceUnits.Kilometers);
        var miles = Berlin.CalculateDistance(Paris, DistanceUnits.Miles);
        var back = Paris.CalculateDistance(Berlin.Latitude, Berlin.Longitude, DistanceUnits.Kilometers);

        // Assert
        kilometers.ShouldBe(877.5, tolerance: 0.5);
        (kilometers / miles).ShouldBe(1.609344, tolerance: 1e-9);
        back.ShouldBe(kilometers, tolerance: 1e-9);
    }

    [Theory]
    // A degree of latitude is a 360th of 40,030 km.
    [InlineData(0, 0, 1, 0, 111.195)]
    // Across the date line, not around the earth.
    [InlineData(0, 179.5, 0, -179.5, 111.195)]
    [InlineData(0, 0, 0, 180, 20_015.087)]
    [InlineData(48.1, 17.1, 48.1, 17.1, 0)]
    // A few metres.
    [InlineData(48.1, 17.1, 48.10001, 17.1, 0.001112)]
    public void CalculateDistance_OfTwoPoints_IsRight(double latitude, double longitude, double latitudeEnd, double longitudeEnd, double expected)
    {
        // Arrange
        var start = new Location(latitude, longitude, Noon);

        // Act
        var distance = start.CalculateDistance(latitudeEnd, longitudeEnd, DistanceUnits.Kilometers);

        // Assert
        distance.ShouldBe(expected, tolerance: Math.Max(expected * 1e-4, 1e-9));
    }

    [Theory]
    [InlineData(NavigationMode.None, "geo:48.1435,-17.1?q=48.1435,-17.1(Bus%20stop%20%281%29)")]
    [InlineData(NavigationMode.Default, "google.navigation:q=48.1435,-17.1")]
    [InlineData(NavigationMode.Transit, "google.navigation:q=48.1435,-17.1")]
    [InlineData(NavigationMode.Walking, "google.navigation:q=48.1435,-17.1&mode=w")]
    [InlineData(NavigationMode.Bicycling, "google.navigation:q=48.1435,-17.1&mode=b")]
    [InlineData(NavigationMode.Driving, "google.navigation:q=48.1435,-17.1&mode=d")]
    public async Task OpenOnWearOS_OfAPoint_IsTheLinkOfMapApps(NavigationMode mode, string expected)
    {
        // Arrange
        var launcher = new FakeLauncher();
        var map = new WearOSMap(launcher);

        // Act
        var isOpened = await map.TryOpenAsync(48.1435, -17.1, new MapLaunchOptions { Name = "Bus stop (1)", NavigationMode = mode });

        // Assert
        isOpened.ShouldBeTrue();
        launcher.Opened.ShouldBe([expected]);
    }

    [Fact]
    public async Task OpenOnWearOS_OfAVerySmallNumber_HasNoExponent()
    {
        // Arrange
        var launcher = new FakeLauncher();

        // Act
        await new WearOSMap(launcher).TryOpenAsync(0.00001, 0);

        // Assert
        launcher.Opened.ShouldBe(["geo:0.00001,0?q=0.00001,0"]);
    }

    [Fact]
    public async Task OpenOnWearOS_OfAnAddress_SearchesForIt()
    {
        // Arrange
        var launcher = new FakeLauncher();
        var map = new WearOSMap(launcher);
        var place = new Placemark
        {
            FeatureName = "Town hall",
            Thoroughfare = "Hlavná",
            SubThoroughfare = "1 & 2",
            PostalCode = "811 01",
            Locality = "Bratislava",
            CountryCode = "SK",
        };

        // Act
        await map.TryOpenAsync(place);
        await map.TryOpenAsync(place, new MapLaunchOptions { NavigationMode = NavigationMode.Walking });
        await map.TryOpenAsync(new Placemark { FeatureName = "Eiffel Tower" });

        // Assert
        const string address = "Hlavn%C3%A1%201%20%26%202%2C%20811%2001%20Bratislava%2C%20SK";
        launcher.Opened.ShouldBe([
            $"geo:0,0?q={address}",
            $"google.navigation:q={address}&mode=w",
            "geo:0,0?q=Eiffel%20Tower",
        ]);
    }

    [Fact]
    public async Task Open_OfAPlacemarkWithALocation_OpensThatPointWithItsName()
    {
        // Arrange
        var launcher = new FakeLauncher();
        var map = new WearOSMap(launcher);
        var place = new Placemark { Location = Berlin, FeatureName = "Alexanderplatz", Locality = "Berlin" };

        // Act
        await map.TryOpenAsync(place);
        await map.TryOpenAsync(place, new MapLaunchOptions { Name = "Home" });
        await map.TryOpenAsync(Berlin);

        // Assert
        launcher.Opened.ShouldBe(["geo:52.52,13.405?q=52.52,13.405(Alexanderplatz)", "geo:52.52,13.405?q=52.52,13.405(Home)", "geo:52.52,13.405?q=52.52,13.405"]);
    }

    [Fact]
    public async Task Open_OnAWatchWithoutAMapApp_ThrowsAndTryOpenIsFalse()
    {
        // Arrange
        var map = new WearOSMap(new FakeLauncher { CanOpen = false });
        var place = new Placemark { Locality = "Berlin" };

        // Act
        var isOpened = await map.TryOpenAsync(Berlin);
        Func<Task>[] opening = [() => map.OpenAsync(Berlin), () => map.OpenAsync(52.52, 13.405), () => map.OpenAsync(place)];

        // Assert
        isOpened.ShouldBeFalse();
        foreach (var open in opening)
        {
            await open.ShouldThrowAsync<FeatureNotSupportedException>();
        }
    }

    [Theory]
    [InlineData(90.1, 0)]
    [InlineData(-90.1, 0)]
    [InlineData(double.NaN, 0)]
    [InlineData(0, 180.1)]
    [InlineData(0, -180.1)]
    [InlineData(0, double.NaN)]
    public async Task APointThatIsNowhere_IsRefused(double latitude, double longitude)
    {
        // Arrange
        await using var services = CreatePreview();
        var map = services.GetRequiredService<IMap>();
        var geocoding = services.GetRequiredService<IGeocoding>();

        // Act
        var open = () => map.TryOpenAsync(latitude, longitude);
        var find = () => geocoding.GetPlacemarksAsync(latitude, longitude, TestContext.Current.CancellationToken);

        // Assert
        await open.ShouldThrowAsync<ArgumentOutOfRangeException>();
        await find.ShouldThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task APlaceOfNothing_IsRefused()
    {
        // Arrange
        await using var services = CreatePreview();
        var map = services.GetRequiredService<IMap>();
        var geocoding = services.GetRequiredService<IGeocoding>();

        // Act
        var open = () => map.TryOpenAsync(new Placemark { Locality = " " });
        var find = () => geocoding.GetLocationsAsync(" ", TestContext.Current.CancellationToken);

        // Assert
        await open.ShouldThrowAsync<ArgumentException>();
        await find.ShouldThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task PreviewsPlaces_AreNearTheUserAndStayWhereTheyAre()
    {
        // Arrange
        var clock = new ManualClock();
        await using var services = CreatePreview(settings => settings with { Speed = 5 }, clock);
        var watch = services.GetRequiredService<ISimulatedWatch>();
        var geocoding = services.GetRequiredService<IGeocoding>();
        var user = watch.ReadUser().Location!;
        var token = TestContext.Current.CancellationToken;

        // Act
        var castle = (await geocoding.GetLocationsAsync("Castle", token)).ShouldHaveSingleItem();
        clock.Advance(TimeSpan.FromMinutes(3));
        var walked = watch.ReadUser().Location!.CalculateDistance(user, DistanceUnits.Kilometers);
        var again = (await geocoding.GetLocationsAsync(" castle ", token)).ShouldHaveSingleItem();
        var station = (await geocoding.GetLocationsAsync("Station", token)).ShouldHaveSingleItem();
        var place = (await geocoding.GetPlacemarksAsync(castle, token)).ShouldHaveSingleItem();
        var placeAgain = (await geocoding.GetPlacemarksAsync(castle, token)).ShouldHaveSingleItem();

        // Assert
        walked.ShouldBeGreaterThan(0.1);
        again.CalculateDistance(castle, DistanceUnits.Kilometers).ShouldBe(0);
        station.CalculateDistance(castle, DistanceUnits.Kilometers).ShouldBeGreaterThan(0.1);
        castle.CalculateDistance(user, DistanceUnits.Kilometers).ShouldBeInRange(0.01, 3.5);
        place.Location!.CalculateDistance(castle, DistanceUnits.Kilometers).ShouldBe(0);
        place.Locality.ShouldBe("Sampletown");
        place.FeatureName.ShouldBe($"{place.Thoroughfare} {place.SubThoroughfare}");
        placeAgain.FeatureName.ShouldBe(place.FeatureName);
    }

    [Fact]
    public async Task PreviewsWatchWithoutAConnection_FindsNoPlaces()
    {
        // Arrange
        await using var services = CreatePreview(settings => settings with { IsOnline = false });
        var geocoding = services.GetRequiredService<IGeocoding>();

        // Act
        var find = () => geocoding.GetPlacemarksAsync(Berlin, TestContext.Current.CancellationToken);
        var locate = () => geocoding.GetLocationsAsync("Castle", TestContext.Current.CancellationToken);

        // Assert
        geocoding.IsSupported.ShouldBeTrue();
        await find.ShouldThrowAsync<IOException>();
        await locate.ShouldThrowAsync<IOException>();
    }

    [Fact]
    public async Task Find_ThatIsCancelled_StopsWaiting()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        var geocoding = new SilentGeocoding();

        // Act
        var finding = geocoding.GetPlacemarksAsync(1, 2, cancellation.Token);
        var locating = geocoding.GetLocationsAsync("Castle", cancellation.Token);
        await cancellation.CancelAsync();

        // Assert
        finding.IsCanceled.ShouldBeTrue();
        locating.IsCanceled.ShouldBeTrue();
    }

    [Fact]
    public async Task WithoutAWatch_NoPlacesAreFound()
    {
        // Arrange
        await using var services = new ServiceCollection().AddLogging().AddMaps().BuildServiceProvider();
        var geocoding = services.GetRequiredService<IGeocoding>();

        // Act
        var find = () => geocoding.GetPlacemarksAsync(Berlin, TestContext.Current.CancellationToken);

        // Assert
        geocoding.IsSupported.ShouldBeFalse();
        await find.ShouldThrowAsync<FeatureNotSupportedException>();
    }

    [Fact]
    public void ApplesAnswer_IsReadWithItsParts()
    {
        // Arrange
        const string json = """
            [{"latitude":37.33182,"longitude":-122.03118,"name":"Apple Infinite Loop","countryCode":"US","country":"United States",
              "postalCode":"95014","adminArea":"CA","subAdminArea":"Santa Clara County","locality":"Cupertino","subLocality":"North",
              "thoroughfare":"Infinite Loop","subThoroughfare":"1"},
             {"latitude":1,"longitude":2}]
            """;

        // Act
        var places = ApplePlace.Read(json, Noon);

        // Assert
        places.ShouldBe([
            new Placemark
            {
                Location = new Location(37.33182, -122.03118, Noon),
                FeatureName = "Apple Infinite Loop",
                CountryCode = "US",
                CountryName = "United States",
                PostalCode = "95014",
                AdminArea = "CA",
                SubAdminArea = "Santa Clara County",
                Locality = "Cupertino",
                SubLocality = "North",
                Thoroughfare = "Infinite Loop",
                SubThoroughfare = "1",
            },
            new Placemark { Location = new Location(1, 2, Noon) },
        ]);
        ApplePlace.Read("[]", Noon).ShouldBeEmpty();
    }

    private static ServiceProvider CreatePreview(Func<PreviewSettings, PreviewSettings>? change = null, TimeProvider? clock = null)
    {
        var watch = new PreviewWatch(PreviewPlatform.WearOS);
        watch.Settings = change is null ? watch.Settings : change(watch.Settings);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TestWatchEvents.Unguarded);
        services.AddSingleton(clock ?? TimeProvider.System);
        services.AddMaps();
        services.AddSingleton(new DialogService(new WatchiousTexts()));
        PreviewEssentials.AddTo(services, watch);
        return services.BuildServiceProvider();
    }

    private sealed class FakeLauncher : ILauncher
    {
        public bool CanOpen { get; init; } = true;

        public List<string> Opened { get; } = [];

        public Task<bool> CanOpenAsync(Uri uri)
        {
            return Task.FromResult(CanOpen);
        }

        public Task<bool> OpenAsync(Uri uri)
        {
            // As WearOSLauncher hands it to Android.
            Opened.Add(uri.AbsoluteUri);
            return Task.FromResult(CanOpen);
        }

        public Task<OpenOnPhoneResult> OpenOnPhoneAsync(Uri uri)
        {
            return Task.FromResult(OpenOnPhoneResult.Failed);
        }
    }

    private sealed class SilentGeocoding : GeocodingService
    {
        public override bool IsSupported => true;

        protected override Task<IReadOnlyList<Placemark>> FindAsync(double latitude, double longitude)
        {
            return new TaskCompletionSource<IReadOnlyList<Placemark>>().Task;
        }

        protected override Task<IReadOnlyList<Placemark>> FindAsync(string address)
        {
            return new TaskCompletionSource<IReadOnlyList<Placemark>>().Task;
        }
    }
}
