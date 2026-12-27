using Shouldly;
using Watchious.Essentials;
using Xunit;

namespace Watchious.Core.Tests;

public class SpeechTextTests
{
    [Theory]
    [InlineData("Hello there", 11, "Hello there")]
    [InlineData("  Hello  ", 20, "Hello")]
    [InlineData("One. Two three four", 12, "One.|Two three|four")]
    [InlineData("One two! Three four", 12, "One two!|Three four")]
    [InlineData("One\nTwo three", 10, "One|Two three")]
    [InlineData("Version 3.14 is here", 12, "Version 3.14|is here")]
    [InlineData("一二三。四五六", 5, "一二三。|四五六")]
    [InlineData("One    two", 5, "One|two")]
    [InlineData("abcdefghij", 4, "abcd|efgh|ij")]
    [InlineData("abc😀def", 4, "abc|😀de|f")]
    public void Split_PrefersTheEndOfASentenceThenOfAWord(string text, int maxLength, string expected)
    {
        // Act
        var parts = SpeechText.Split(text, maxLength);

        // Assert
        parts.ShouldBe(expected.Split('|'));
    }

    [Fact]
    public void Split_LosesNoWord()
    {
        // Arrange
        var text = string.Join(" ", Enumerable.Range(1, 5_000).Select(number => number % 7 == 0 ? $"word{number}." : $"word{number}"));

        // Act
        var parts = SpeechText.Split(text, 4_000);

        // Assert
        parts.SkipLast(1).ShouldAllBe(part => part.Length <= 4_000 && part.Length > 3_800);
        string.Join(" ", parts).ShouldBe(text);
    }
}
