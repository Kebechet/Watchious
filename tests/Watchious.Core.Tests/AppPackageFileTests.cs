using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Essentials;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class AppPackageFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-raw").FullName;

    public AppPackageFileTests()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "plans"));
        File.WriteAllText(Path.Combine(_folder, "seed.json"), "seed");
        File.WriteAllText(Path.Combine(_folder, "plans", "week.json"), "week");
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }

    [Theory]
    [InlineData("seed.json", "seed")]
    [InlineData("plans/week.json", "week")]
    [InlineData(@"plans\week.json", "week")]
    public void Open_FindsTheFileByItsPath(string filename, string text)
    {
        // Act
        using var reader = new StreamReader(AppPackageFile.Open(_folder, filename));

        // Assert
        reader.ReadToEnd().ShouldBe(text);
    }

    // As on a watch, and other than File.Exists on Windows and a Mac.
    [Theory]
    [InlineData("missing.json")]
    [InlineData("Seed.json")]
    [InlineData("Plans/week.json")]
    [InlineData("plans")]
    [InlineData("missing/week.json")]
    public void Open_NoSuchFile_SaysWhereItBelongs(string filename)
    {
        // Act
        var open = () => AppPackageFile.Open(_folder, filename);

        // Assert
        AppPackageFile.Find(_folder, filename).ShouldBeNull();
        open.ShouldThrow<FileNotFoundException>().Message.ShouldContain("Resources/Raw");
    }

    [Theory]
    [InlineData("../seed.json")]
    [InlineData("plans/../seed.json")]
    [InlineData("/seed.json")]
    [InlineData(@"C:\seed.json")]
    [InlineData(" ")]
    public void Path_OutsideOfTheFolder_Throws(string filename)
    {
        // Act
        var find = () => AppPackageFile.Find(_folder, filename);

        // Assert
        find.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public async Task Preview_WithoutTheFile_ThrowsAsTheWatchesDo()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TestWatchEvents.Unguarded);
        PreviewEssentials.AddTo(services, new PreviewWatch(PreviewPlatform.WearOS));
        await using var provider = services.BuildServiceProvider();
        var files = provider.GetRequiredService<IFileSystem>();

        // Act
        var exists = await files.AppPackageFileExistsAsync("missing.json");
        var open = async () => await files.OpenAppPackageFileAsync("missing.json");

        // Assert
        exists.ShouldBeFalse();
        await open.ShouldThrowAsync<FileNotFoundException>();
    }

    [Fact]
    public void Channel_SilentWithASound_Throws()
    {
        // Arrange
        var options = new NotificationOptions();

        // Act
        var add = () => options.AddChannel(new NotificationChannel("rest", "Rest") { IsSilent = true, Sound = "chime" });

        // Assert
        add.ShouldThrow<ArgumentException>().Message.ShouldContain("'rest'");
        options.AddChannel(new NotificationChannel("rest", "Rest") { Sound = "chime" }).Channels.ShouldHaveSingleItem().Sound.ShouldBe("chime");
    }
}
