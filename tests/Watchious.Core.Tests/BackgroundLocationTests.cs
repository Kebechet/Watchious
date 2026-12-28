using System.Reflection;
using System.Reflection.Emit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

// GeolocationListeningRequest.Background. What its property does to the build is in BackgroundPropertiesTests.
public sealed class BackgroundLocationTests : IDisposable
{
    private readonly ManualClock _clock = new();
    private ServiceProvider? _services;

    public void Dispose()
    {
        _services?.Dispose();
    }

    [Fact]
    public async Task Listening_InAnAppThatDoesntAllowTheBackground_ThrowsAndNamesTheProperty()
    {
        // Arrange
        var geolocation = CreatePreview(isDeclared: false);

        // Act
        var start = () => geolocation.StartListeningForegroundAsync(new GeolocationListeningRequest { Background = new BackgroundListening() });

        // Assert
        var exception = await start.ShouldThrowAsync<FeatureNotSupportedException>();
        exception.Message.ShouldContain("<WatchiousBackgroundLocation>true</WatchiousBackgroundLocation>");
        geolocation.IsListeningForeground.ShouldBeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listening_GivesPositions(bool isInBackground)
    {
        // Arrange
        var geolocation = CreatePreview(isDeclared: isInBackground);
        var positions = 0;
        geolocation.LocationChanged += (_, _) => positions++;

        // Act
        var isStarted = await geolocation.StartListeningForegroundAsync(new GeolocationListeningRequest { Background = isInBackground ? new BackgroundListening() : null });
        _clock.Advance(TimeSpan.FromSeconds(1));
        geolocation.StopListeningForeground();
        _clock.Advance(TimeSpan.FromSeconds(1));

        // Assert
        isStarted.ShouldBeTrue();
        positions.ShouldBe(1);
    }

    private IGeolocation CreatePreview(bool isDeclared)
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("App"), AssemblyBuilderAccess.Run);
        if (isDeclared)
        {
            var attribute = typeof(AssemblyMetadataAttribute).GetConstructor([typeof(string), typeof(string)])!;
            assembly.SetCustomAttribute(new CustomAttributeBuilder(attribute, ["WatchiousBackgroundLocation", "true"]));
        }

        var services = new ServiceCollection();
        services.AddSingleton(TestWatchEvents.Unguarded);
        services.AddSingleton<TimeProvider>(_clock);
        PreviewEssentials.AddTo(services, new PreviewWatch(PreviewPlatform.WearOS) { AppAssembly = assembly });
        services.AddLogging(logging => logging.ClearProviders());
        _services = services.BuildServiceProvider();
        return _services.GetRequiredService<IGeolocation>();
    }
}
