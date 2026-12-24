using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

public class PreviewGoldenTests
{
    public static TheoryData<string> FileNames => [.. GoldenFile.Names];

    [Theory]
    [MemberData(nameof(FileNames))]
    public void Preview_BecomesTheRecordedTree(string name)
    {
        // Arrange
        using var page = new PreviewPage("wearos");

        foreach (var batch in GoldenFile.Parse(GoldenFile.Read(name)))
        {
            // Act
            var failure = page.Apply(batch.Patches);

            // Assert
            if (batch.Tree.Count == 0)
            {
                failure.ShouldNotBeNull();
            }
            else
            {
                failure.ShouldBeNull();
                page.Tree.Split('\n').ShouldBe(batch.Tree);
            }
        }

        page.Warnings.ShouldBeEmpty();
    }
}
