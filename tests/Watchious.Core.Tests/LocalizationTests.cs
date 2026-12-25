using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Essentials;
using Watchious.Hosting;
using Watchious.Samples.Counter.Resources;
using Xunit;

namespace Watchious.Core.Tests;

public partial class LocalizationTests
{
    [Fact]
    public async Task App_HasALocalizer_WithoutAnythingInItsBuilder()
    {
        // Arrange
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("sk-SK");
        await using var app = CreateBuilder().Build();

        // Act
        var texts = app.Services.GetRequiredService<IStringLocalizer<Strings>>();

        // Assert
        texts["Count", 3].Value.ShouldBe("Počet: 3");
    }

    [Fact]
    public async Task NotificationTexts_ComeFromTheServices_AndFollowTheWatchsLanguage()
    {
        // Arrange
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        var builder = CreateBuilder();
        builder.ConfigureNotifications(notifications => notifications.AddChannel(new NotificationChannel("fixed", "Fixed")));
        builder.ConfigureNotifications((notifications, services) =>
        {
            var texts = services.GetRequiredService<IStringLocalizer<Strings>>();
            notifications
                .AddChannel(new NotificationChannel("urgent", texts["Urgent"]))
                .AddCategory("reminder", new NotificationAction("done", texts["Done"]));
        });
        await using var app = builder.Build();
        var options = app.Services.GetRequiredService<NotificationOptions>();
        var english = options.Channels.Select(channel => channel.Name).ToList();

        // Act
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("sk-SK");
        options.Reload();

        // Assert
        english.ShouldBe(["Fixed", "Urgent"]);
        options.Channels.Select(channel => channel.Name).ShouldBe(["Fixed", "Naliehavé"]);
        options.Categories.Single().Actions.Single().Title.ShouldBe("Hotovo");
    }

    [Fact]
    public void MistakeInTheNotifications_StopsTheBuild()
    {
        // Arrange
        var builder = CreateBuilder();
        builder.ConfigureNotifications((_, services) => services.GetRequiredService<LocalizationTests>());

        // Act
        var build = () => builder.Build();

        // Assert
        build.ShouldThrow<InvalidOperationException>();
    }

    // A text without a translation comes in English and would go unnoticed; a wrong placeholder throws in one language only.
    [Theory]
    [InlineData("samples/Watchious.Samples.Counter/Resources", "sk")]
    [InlineData("samples/Watchious.Samples.Counter/Resources", "ar")]
    [InlineData("src/Watchious.Templates/content/watchious/Resources", "de")]
    public void Translation_HasEveryText_WithItsPlaceholders(string folder, string language)
    {
        // Arrange
        var path = Path.Combine(HostCoverageTests.FindRepositoryRoot(), folder);

        // Act
        var texts = ReadPlaceholders(Path.Combine(path, "Strings.resx"));
        var translations = ReadPlaceholders(Path.Combine(path, $"Strings.{language}.resx"));

        // Assert
        texts.ShouldNotBeEmpty();
        translations.ShouldBe(texts);
    }

    private static WatchiousAppBuilder CreateBuilder()
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.UseWatchiousApp<ChangingPage>();
        return builder;
    }

    private static List<string> ReadPlaceholders(string path)
    {
        return XDocument.Load(path).Root!.Elements("data")
            .Select(data => $"{data.Attribute("name")!.Value}: {string.Join(' ', Placeholder().Matches(data.Element("value")!.Value).Select(match => match.Value).Order())}")
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    [GeneratedRegex(@"\{\d+")]
    private static partial Regex Placeholder();
}
