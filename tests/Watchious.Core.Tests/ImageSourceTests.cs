using Shouldly;
using Watchious.Controls;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class ImageSourceTests
{
    [Theory]
    [InlineData("89504E470D0A1A0A00", "data:image/png;base64,iVBORw0KGgoA")]
    [InlineData("FFD8FFE0", "data:image/jpeg;base64,/9j/4A==")]
    [InlineData("524946460100000057454250", "data:image/webp;base64,UklGRgEAAABXRUJQ")]
    public async Task FromStreamAsync_NamesTheTypeOfThePicture(string bytes, string source)
    {
        // Arrange
        using var stream = new MemoryStream(Convert.FromHexString(bytes));

        // Act
        var result = await ImageSource.FromStreamAsync(stream, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(source);
    }

    [Theory]
    [InlineData("")]
    [InlineData("3C737667")]
    [InlineData("5249464601000000")]
    public void FromBytes_SomethingElse_Throws(string bytes)
    {
        // Act
        Action convert = () => ImageSource.FromBytes(Convert.FromHexString(bytes));

        // Assert
        convert.ShouldThrow<ArgumentException>().Message.ShouldContain("PNG, JPEG or WebP");
    }
}
