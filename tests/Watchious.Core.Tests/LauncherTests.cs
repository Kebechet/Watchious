using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class LauncherTests
{
    private static readonly Uri WebPage = new("https://example.com/a?b=c");

    [Theory]
    [InlineData(nameof(PreviewPlatform.WearOS), nameof(OpenOnPhoneResult.Opened))]
    [InlineData(nameof(PreviewPlatform.watchOS), nameof(OpenOnPhoneResult.Offered))]
    public async Task OpenOnPhone_WebPage_IsOpenedOrOffered(string platform, string expected)
    {
        // Arrange
        await using var services = CreatePreview(platform);

        // Act
        var result = await services.GetRequiredService<ILauncher>().OpenOnPhoneAsync(WebPage);

        // Assert
        result.ToString().ShouldBe(expected);
    }

    [Fact]
    public async Task OpenOnPhone_OtherLinkOnAnAppleWatch_IsNotSupported()
    {
        // Arrange
        await using var wearOS = CreatePreview(nameof(PreviewPlatform.WearOS));
        await using var watchOS = CreatePreview(nameof(PreviewPlatform.watchOS));
        var link = new Uri("market://details?id=com.example.app");

        // Act
        var result = await wearOS.GetRequiredService<ILauncher>().OpenOnPhoneAsync(link);
        var offer = async () => await watchOS.GetRequiredService<ILauncher>().OpenOnPhoneAsync(link);

        // Assert
        result.ShouldBe(OpenOnPhoneResult.Opened);
        var exception = await offer.ShouldThrowAsync<FeatureNotSupportedException>();
        exception.Message.ShouldContain("market://details");
    }

    [Theory]
    [InlineData("tel:+421900123456", true, true)]
    [InlineData("sms:+421900123456", true, true)]
    [InlineData("https://example.com", false, true)]
    [InlineData("mailto:someone@example.com", false, false)]
    public async Task Open_OnTheWatch_OnlyWhatItKnows(string link, bool canOpen, bool isOpened)
    {
        // Arrange
        await using var services = CreatePreview(nameof(PreviewPlatform.watchOS));
        var launcher = services.GetRequiredService<ILauncher>();

        // Act
        var canOpenResult = await launcher.CanOpenAsync(new Uri(link));
        var openResult = await launcher.OpenAsync(new Uri(link));

        // Assert
        canOpenResult.ShouldBe(canOpen);
        openResult.ShouldBe(isOpened);
    }

    // A terminal ends a link at the first space.
    [Fact]
    public async Task Log_HasLinksThatCanBeCopied()
    {
        // Arrange
        using var log = new RecordingLoggerProvider();
        await using var services = CreatePreview(nameof(PreviewPlatform.WearOS), log);
        var launcher = services.GetRequiredService<ILauncher>();
        var link = new Uri("https://example.com/search?q=two%20words");

        // Act
        await launcher.OpenAsync(link);
        await launcher.OpenOnPhoneAsync(link);

        // Assert
        log.Entries.Select(entry => entry.Message).ShouldBe(
            ["Opens https://example.com/search?q=two%20words on the watch", "Opens https://example.com/search?q=two%20words on the phone"]);
    }

    [Fact]
    public async Task RelativeLink_SaysThatAPageOpensWithNavigation()
    {
        // Arrange
        await using var services = CreatePreview(nameof(PreviewPlatform.WearOS));
        var launcher = services.GetRequiredService<ILauncher>();
        var page = new Uri("/settings", UriKind.Relative);

        // Act
        var calls = new Func<Task>[] { () => launcher.CanOpenAsync(page), () => launcher.OpenAsync(page), () => launcher.OpenOnPhoneAsync(page) };

        // Assert
        foreach (var call in calls)
        {
            var exception = await call.ShouldThrowAsync<ArgumentException>();
            exception.Message.ShouldContain("INavigation");
        }
    }

    [Fact]
    public async Task Browser_OpensOnlyWebPages_AndThePreviewHasNone()
    {
        // Arrange
        await using var services = CreatePreview(nameof(PreviewPlatform.WearOS));
        var browser = services.GetRequiredService<IBrowser>();

        // Act
        var isOpened = await browser.OpenAsync(WebPage);
        var call = async () => await browser.OpenAsync(new Uri("tel:123"));

        // Assert
        isOpened.ShouldBeFalse();
        await call.ShouldThrowAsync<ArgumentException>();
    }

    private static ServiceProvider CreatePreview(string platform, RecordingLoggerProvider? log = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(logging =>
        {
            if (log is not null)
            {
                logging.AddProvider(log);
            }
        });
        services.AddSingleton(TestWatchEvents.Unguarded);
        PreviewEssentials.AddTo(services, new PreviewWatch(Enum.Parse<PreviewPlatform>(platform)));
        return services.BuildServiceProvider();
    }
}
