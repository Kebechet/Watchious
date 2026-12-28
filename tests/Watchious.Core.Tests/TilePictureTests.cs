using System.Diagnostics;
using Shouldly;
using SkiaSharp;
using Watchious.Images;
using Xunit;

namespace Watchious.Core.Tests;

// The pictures that the build draws for Wear OS's list of Tiles.
public sealed class TilePictureTests : IDisposable
{
    private static readonly SKColor Container = SKColor.Parse("#332e3c");
    private static readonly SKColor Primary = SKColor.Parse("#e9ddff");
    private static readonly SKColor Track = SKColor.Parse("#575063");
    private static readonly SKColor Text = SKColor.Parse("#f6edff");

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-tiles-").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void IconNames_AreThoseOfThePreview()
    {
        // Arrange
        using var page = new PreviewPage("wearos");
        var composeNames = File.ReadAllLines(Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.SourceGenerators", "MaterialIcons.txt"));
        var icons = Enum.GetNames<Watchious.Controls.Icon>();

        // Act
        var names = composeNames.Select(name => MaterialIconFont.NameOf(null, name)).Concat(icons.Select(icon => MaterialIconFont.NameOf(icon, null)));

        // Assert
        composeNames.Length.ShouldBeGreaterThan(2000);
        var previewNames = page.Evaluate($$"""
            [...{{List(composeNames)}}.map(ownName => ({ ownName })), ...{{List(icons)}}.map(icon => ({ icon }))]
                .map(icon => window.watchiousIcons.nameOf(icon)).join()
            """);
        string.Join(',', names).ShouldBe(previewNames);
    }

    [Fact]
    public void Icons_AreAllInTheFont()
    {
        // Act
        var missing = Enum.GetNames<Watchious.Controls.Icon>().Where(icon =>
        {
            using var path = MaterialIconFont.CreatePath(MaterialIconFont.NameOf(icon, null)!, SKRect.Create(100, 100));
            return path is null || path.Bounds.IsEmpty || !SKRect.Create(-1, -1, 102, 102).Contains(path.Bounds);
        });

        // Assert
        missing.ShouldBeEmpty();
        MaterialIconFont.CreatePath("no_such_icon", SKRect.Create(100, 100)).ShouldBeNull();
        MaterialIconFont.NameOf(null, null).ShouldBeNull();
    }

    [Fact]
    public void Value_IsARingAndAText()
    {
        // Act
        using var tile = Draw(new TilePicture("", "Steps") { Text = "6,240", Value = 0.5, Icon = "Walk" });

        // Assert: the ring's right side is filled, and its left side isn't.
        tile.Info.Size.ShouldBe(new SKSizeI(400, 400));
        tile.GetPixel(200, 10).ShouldBe(SKColors.Black);
        tile.GetPixel(300, 120).ShouldBe(Container);
        tile.GetPixel(147, 214).ShouldBe(Primary);
        tile.GetPixel(67, 214).ShouldBe(Track);
        Has(tile, new SKRectI(170, 190, 360, 240), Text).ShouldBeTrue();
        Has(tile, new SKRectI(95, 200, 120, 230), Primary).ShouldBeTrue();
        Has(tile, new SKRectI(150, 55, 250, 85), SKColors.White).ShouldBeTrue();
    }

    [Fact]
    public void Text_IsWrapped_AndEndsInsideOfItsContainer()
    {
        // Act
        using var tile = Draw(new TilePicture("", "Weather") { Text = string.Join(' ', Enumerable.Repeat("Sunny, in the evening rain", 10)) });

        // Assert
        Has(tile, new SKRectI(62, 150, 338, 180), Text).ShouldBeTrue();
        Has(tile, new SKRectI(62, 240, 338, 280), Text).ShouldBeTrue();
        Has(tile, new SKRectI(62, 290, 338, 330), Text).ShouldBeFalse();
        Has(tile, new SKRectI(342, 100, 400, 330), Text).ShouldBeFalse();
    }

    [Fact]
    public void WithoutATextAndAValue_TheIconIsInTheMiddle()
    {
        // Act
        using var tile = Draw(new TilePicture("", "Steps") { MaterialIcon = "Square" });

        // Assert
        tile.GetPixel(200, 214).ShouldBe(Primary);
        Has(tile, new SKRectI(45, 100, 160, 330), Primary).ShouldBeFalse();
    }

    [Fact]
    public async Task Tool_DrawsEachPicture_WithTheAppsIconAndItsImages()
    {
        // Arrange
        var logo = Write("logo.svg", """<svg xmlns="http://www.w3.org/2000/svg" width="10" height="10"><rect width="10" height="10" fill="#00ff00"/></svg>""");
        var icon = Write("icon.settings", $"platform=wearos\nforeground={logo}\nforeground-size=10%\nbackground-color=#0000ff");

        // Act
        var (exitCode, output) = await RunAsync("drawable-nodpi/a.png\tSteps\t\t\t\t\tlogo\ndrawable-b+sk-nodpi/a.png\tKroky\t\t\t\t\tlogo\n", $"icon-settings={icon}", $"image={logo}");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldNotContain("warning");
        using var tile = SKBitmap.Decode(File.ReadAllBytes(Path.Combine(_folder, "drawable-nodpi", "a.png")));
        tile.GetPixel(190, 20).ShouldBe(SKColors.Blue);
        tile.GetPixel(200, 214).ShouldBe(Primary);
        File.Exists(Path.Combine(_folder, "drawable-b+sk-nodpi", "a.png")).ShouldBeTrue();
    }

    [Fact]
    public async Task Tool_LettersThatItsFontLacks_AreLeftOut()
    {
        // Act
        var (exitCode, output) = await RunAsync("drawable-nodpi/a.png\t歩数\t6,240\t\t\t\t\ndrawable-b+sk-nodpi/a.png\tŤuknutia\t\t\t\t\t\ndrawable-b+ar-nodpi/a.png\tاليوم\t\t\t\t\t\n");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain("App.csproj : warning WATCHIOUS042 : The picture for the watch's list of Tiles, drawable-nodpi/a.png, can't have its texts");
        output.ShouldContain("drawable-b+ar-nodpi/a.png, can't have its texts");
        output.ShouldNotContain("drawable-b+sk-nodpi");
        using var tile = SKBitmap.Decode(File.ReadAllBytes(Path.Combine(_folder, "drawable-nodpi", "a.png")));
        tile.Pixels.Distinct().Count(color => color == SKColors.White || color == Text).ShouldBe(0);
        File.Exists(Path.Combine(_folder, "drawable-b+sk-nodpi", "a.png")).ShouldBeTrue();
        File.Exists(Path.Combine(_folder, "drawable-b+ar-nodpi", "a.png")).ShouldBeFalse();
    }

    [Fact]
    public async Task Tool_AnImageTheAppDoesntHave_IsAnError()
    {
        // Act
        var (exitCode, output) = await RunAsync("drawable-nodpi/a.png\tSteps\t\t\t\t\tlogo\n");

        // Assert
        exitCode.ShouldBe(1);
        output.ShouldContain("App.csproj : error WATCHIOUS041 : WatchiousGlanceCard: the Image 'logo' isn't one of the app's images");
    }

    private static SKBitmap Draw(TilePicture picture)
    {
        using var tile = TilePictureRenderer.Draw(picture, appIcon: null, notificationIcon: null, image: null);
        return SKBitmap.FromImage(tile);
    }

    private static bool Has(SKBitmap tile, SKRectI area, SKColor color)
    {
        return Enumerable.Range(area.Top, area.Height).Any(y => Enumerable.Range(area.Left, area.Width).Any(x => tile.GetPixel(x, y) == color));
    }

    private static string List(IEnumerable<string> names)
    {
        return $"[{string.Join(',', names.Select(name => $"\"{name}\""))}]";
    }

    private async Task<(int ExitCode, string Output)> RunAsync(string tiles, params string[] lines)
    {
        var settings = Write("tiles.settings", string.Join('\n', ["origin=App.csproj", $"output={_folder}", $"tiles={Write("tiles.txt", tiles)}", .. lines]));
        var start = new ProcessStartInfo("dotnet", [typeof(TilePicture).Assembly.Location, "tiles", settings]) { RedirectStandardOutput = true };
        using var tool = Process.Start(start).ShouldNotBeNull();
        var output = await tool.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await tool.WaitForExitAsync(TestContext.Current.CancellationToken);
        return (tool.ExitCode, output);
    }

    private string Write(string name, string text)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, text);
        return path;
    }
}
