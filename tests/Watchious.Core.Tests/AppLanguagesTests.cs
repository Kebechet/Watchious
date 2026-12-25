using System.Globalization;
using Shouldly;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// The app's languages here are en and sk (Watchious.Core.Tests.csproj). The default culture is the whole process's.
[CollectionDefinition(nameof(AppLanguagesTests), DisableParallelization = true)]
[Collection(nameof(AppLanguagesTests))]
public sealed class AppLanguagesTests : IDisposable
{
    private readonly CultureInfo? _culture = CultureInfo.DefaultThreadCurrentCulture;
    private readonly CultureInfo? _uiCulture = CultureInfo.DefaultThreadCurrentUICulture;

    public void Dispose()
    {
        AppLanguages.Use([]);
        CultureInfo.DefaultThreadCurrentCulture = _culture;
        CultureInfo.DefaultThreadCurrentUICulture = _uiCulture;
    }

    [Theory]
    [InlineData("sk-SK,en-GB", "sk-SK")]
    [InlineData("de-DE,sk-SK,en-GB", "sk-SK")]
    [InlineData("SK", "sk")]
    [InlineData("pt-PT,pt-BR", "pt-BR")]
    [InlineData("zh-Hant-TW", "zh-Hant-TW")]
    [InlineData("sk-SK-u-mu-celsius", "sk-SK")]
    [InlineData("not a language,en-US", "en-US")]
    [InlineData("de-DE,fr-FR", null)]
    [InlineData("", null)]
    public void Find_TakesTheUsersFirstLanguageThatTheAppHas(string preferred, string? expected)
    {
        // Act
        var culture = AppLanguages.Find(AppLanguages.Read(preferred), ["en", "sk", "pt-BR", "zh-Hant"]);

        // Assert
        culture?.Name.ShouldBe(expected);
        (culture is null).ShouldBe(expected is null);
    }

    [Fact]
    public void All_AreTheLanguagesOfTheProject()
    {
        // Assert
        AppLanguages.All.ShouldBe(["en", "ar", "sk"]);
    }

    [Fact]
    public void Use_SetsTheLanguageOfNewThreads_AndFollowsALaterChange()
    {
        // Act
        AppLanguages.Use(["de-DE", "sk-SK"]);
        var first = CultureInfo.DefaultThreadCurrentUICulture;
        var firstFormats = CultureInfo.DefaultThreadCurrentCulture;
        AppLanguages.Use(["en-GB"]);
        var second = CultureInfo.DefaultThreadCurrentUICulture;
        AppLanguages.Use(["de-DE"]);

        // Assert
        first?.Name.ShouldBe("sk-SK");
        firstFormats.ShouldBe(first);
        second?.Name.ShouldBe("en-GB");
        CultureInfo.DefaultThreadCurrentUICulture.ShouldBeNull();
    }

    [Fact]
    public void Use_LeavesTheLanguageThatTheAppChoseItself()
    {
        // Arrange
        AppLanguages.Use(["sk-SK"]);
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-US");

        // Act
        AppLanguages.Use(["sk-SK"]);

        // Assert
        CultureInfo.DefaultThreadCurrentUICulture.Name.ShouldBe("en-US");
    }
}
