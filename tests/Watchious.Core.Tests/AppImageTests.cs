using System.Diagnostics;
using System.Text.RegularExpressions;
using Shouldly;
using SkiaSharp;
using Watchious.Images;
using Xunit;

namespace Watchious.Core.Tests;

public sealed partial class AppImageTests : IDisposable
{
    private const string Logo = """<svg xmlns="http://www.w3.org/2000/svg" width="40" height="20"><rect width="20" height="20" fill="#ff0000"/></svg>""";

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-images-").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData("40,20", 40, 20)]
    [InlineData("40;20", 40, 20)]
    [InlineData(" 40.5 , 20 ", 40.5f, 20)]
    [InlineData("40", 40, 40)]
    public void ParseBaseSize_ReadsMauisForms(string text, float width, float height)
    {
        // Act
        var size = AppImage.ParseBaseSize(text);

        // Assert
        size.ShouldBe(new SKSize(width, height));
    }

    [Theory]
    [InlineData("big")]
    [InlineData("40,")]
    [InlineData("0,20")]
    [InlineData("-40")]
    [InlineData("40,20,10")]
    public void ParseBaseSize_NotASize_Throws(string text)
    {
        // Act
        Action parse = () => AppImage.ParseBaseSize(text);

        // Assert
        parse.ShouldThrow<ImageException>().Message.ShouldContain(text);
    }

    [Fact]
    public void WriteWearOS_DrawsAnSvgForEveryDensityOfAWatch()
    {
        // Arrange
        var image = new AppImage(Write("logo.svg", Logo), null);

        // Act
        AppImageRenderer.WriteWearOS(image, _folder);

        // Assert
        SizeOf("drawable-hdpi/logo.png").ShouldBe(new SKSizeI(60, 30));
        SizeOf("drawable-xhdpi/logo.png").ShouldBe(new SKSizeI(80, 40));
        SizeOf("drawable-xxhdpi/logo.png").ShouldBe(new SKSizeI(120, 60));
    }

    [Fact]
    public void GetShownSize_OfALargeSvg_IsNoLargerThanAScreen()
    {
        // Arrange
        var svg = Write("logo.svg", Logo.Replace("width=\"40\" height=\"20\"", "width=\"4000\" height=\"2000\"", StringComparison.Ordinal));

        // Act
        var size = AppImageRenderer.GetShownSize(new AppImage(svg, null));

        // Assert
        size.Width.ShouldBe(AppImageRenderer.LongestScreenSide, 0.01f);
        size.Height.ShouldBe(AppImageRenderer.LongestScreenSide / 2f, 0.01f);
    }

    [Fact]
    public void WriteWatchOS_KeepsTheEdgesSharpAndTheBackgroundTransparent()
    {
        // Arrange
        var image = new AppImage(Write("logo.svg", Logo), new SKSize(80, 40));

        // Act
        AppImageRenderer.WriteWatchOS(image, _folder);

        // Assert
        using var picture = Read("logo@2x.png");
        picture.Info.Size.ShouldBe(new SKSizeI(160, 80));
        picture.GetPixel(79, 40).ShouldBe(SKColors.Red);
        picture.GetPixel(80, 40).Alpha.ShouldBe((byte)0);
    }

    [Fact]
    public void WriteWatchOS_KeepsAPhotosProportionsWithinTheBaseSize()
    {
        // Arrange
        var image = new AppImage(WritePhoto("photo.jpg", 1200, 800), new SKSize(100, 100));

        // Act
        AppImageRenderer.WriteWatchOS(image, _folder);

        // Assert
        SizeOf("photo@2x.jpg").ShouldBe(new SKSizeI(200, 133));
    }

    [Fact]
    public void WritePreview_WrapsThePictureInItsSizeInPoints()
    {
        // Arrange
        var image = new AppImage(WritePhoto("photo.jpg", 1200, 800), new SKSize(120, 80));

        // Act
        AppImageRenderer.WritePreview(image, _folder);

        // Assert
        var svg = File.ReadAllText(Path.Combine(_folder, "photo.svg"));
        svg.ShouldStartWith("""<svg xmlns="http://www.w3.org/2000/svg" width="120" height="80">""");
        var data = PictureData().Match(svg);
        data.Success.ShouldBeTrue();
        using var picture = SKBitmap.Decode(Convert.FromBase64String(data.Groups[1].Value));
        picture.Info.Size.ShouldBe(new SKSizeI(240, 160));
    }

    [Theory]
    [InlineData(4000, 3000, null, true)]
    [InlineData(4000, 3000, "200,150", false)]
    [InlineData(300, 200, null, false)]
    public async Task Tool_WarnsAboutAnImageFarLargerThanAScreen(int width, int height, string? baseSize, bool warns)
    {
        // Arrange
        var photo = WritePhoto("photo.png", width, height);

        // Act
        var (exitCode, output) = await RunAsync($"image={baseSize}|{photo}");

        // Assert
        exitCode.ShouldBe(0, output);
        output.Contains("App.csproj : warning WATCHIOUS030 : ").ShouldBe(warns, output);
        if (warns)
        {
            output.ShouldContain("183 MB");
            output.ShouldContain("""<WatchiousImage Update="Resources/Images/photo.png" BaseSize="200,200" />""");
        }
    }

    [Fact]
    public async Task Tool_TwoImagesWithOneName_IsAnError()
    {
        // Arrange
        var svg = Write("logo.svg", Logo);
        var png = WritePhoto("logo.png", 10, 10);

        // Act
        var (exitCode, output) = await RunAsync($"image=|{svg}", $"image=|{png}");

        // Assert
        exitCode.ShouldBe(1);
        output.ShouldContain("App.csproj : error WATCHIOUS031 : WatchiousImage: more than one is named 'logo'");
    }

    [Fact]
    public async Task Tool_AnImageItCantRead_IsAnError()
    {
        // Arrange
        var broken = Write("broken.svg", "no picture");

        // Act
        var (exitCode, output) = await RunAsync($"image=|{broken}");

        // Assert
        exitCode.ShouldBe(1);
        output.ShouldContain("App.csproj : error WATCHIOUS031 : WatchiousImage: ");
        output.ShouldContain(broken);
    }

    [GeneratedRegex("href=\"data:image/jpeg;base64,([^\"]+)\"")]
    private static partial Regex PictureData();

    private async Task<(int ExitCode, string Output)> RunAsync(params string[] images)
    {
        var settings = Write("images.settings", string.Join('\n', ["platform=watchos", "origin=App.csproj", $"output={_folder}", .. images]));
        var start = new ProcessStartInfo("dotnet", [typeof(AppImage).Assembly.Location, "images", settings]) { RedirectStandardOutput = true };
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

    private string WritePhoto(string name, int width, int height)
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        surface.Canvas.Clear(SKColors.SteelBlue);
        using var picture = surface.Snapshot();
        using var data = picture.Encode(name.EndsWith(".jpg", StringComparison.Ordinal) ? SKEncodedImageFormat.Jpeg : SKEncodedImageFormat.Png, 90);
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    private SKSizeI SizeOf(string name)
    {
        using var picture = Read(name);
        return picture.Info.Size;
    }

    private SKBitmap Read(string name) => SKBitmap.Decode(File.ReadAllBytes(Path.Combine(_folder, name)));
}
