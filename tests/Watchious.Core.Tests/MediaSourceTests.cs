using Shouldly;
using Watchious.Media;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class MediaSourceTests
{
    private static readonly string FilePath = OperatingSystem.IsWindows() ? @"C:\files\my song.mp3" : "/files/my song.mp3";

    [Theory]
    [InlineData("song.mp3")]
    [InlineData("ftp://example.com/song.mp3")]
    [InlineData("/song.mp3")]
    public void FromUri_OfAnotherAddress_Throws(string address)
    {
        // Act
        var create = () => MediaSource.FromUri(address);

        // Assert
        create.ShouldThrow<ArgumentException>().Message.ShouldContain(address);
    }

    [Fact]
    public void FromFile_OfAShortPath_NamesFromResource()
    {
        // Act
        var create = () => MediaSource.FromFile("music/song.mp3");

        // Assert
        create.ShouldThrow<ArgumentException>().Message.ShouldContain("MediaSource.FromResource");
    }

    [Fact]
    public void FromResource_OutsideOfTheApp_Throws()
    {
        // Act
        var create = () => MediaSource.FromResource("../song.mp3");

        // Assert
        create.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void Sources_OfTheSamePlace_AreEqual()
    {
        // Assert
        MediaSource.FromUri("https://example.com/a.mp3").ShouldBe(MediaSource.FromUri("https://example.com/a.mp3"));
        MediaSource.FromResource("music\\a.mp3").ShouldBe(MediaSource.FromResource("music/a.mp3"));
        MediaSource.FromUri("https://example.com/a.mp3").ShouldNotBe(MediaSource.FromUri("https://example.com/b.mp3"));
    }

    // Media.swift reads it.
    [Fact]
    public void Items_ForTheAppleWatch_HaveAddressesThatItCanOpen()
    {
        // Arrange
        MediaItem[] items =
        [
            new(MediaSource.FromUri("https://example.com/my song.mp3?a=1&b=ž")) { Title = "One", Artist = "Me", Artwork = MediaSource.FromResource("covers/one.png") },
            new(MediaSource.FromFile(FilePath)),
        ];

        // Act
        var json = AppleMedia.Write(items);

        // Assert
        var file = OperatingSystem.IsWindows() ? "file:///C:/files/my%20song.mp3" : "file:///files/my%20song.mp3";
        json.ShouldBe(
            """[{"source":"https://example.com/my%20song.mp3?a=1\u0026b=%C5%BE","title":"One","artist":"Me","artwork":"covers/one.png"},"""
            + $$"""{"source":"{{file}}","title":null,"artist":null,"artwork":null}]""");
    }
}
