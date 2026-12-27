using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

public class PreviewGoldenTests
{
    public static MatrixTheoryData<string, string> Pages => new(["wearos", "watchos"], GoldenFile.Names);

    [Theory]
    [MemberData(nameof(Pages))]
    public void Preview_BecomesTheRecordedTree(string platform, string name)
    {
        // Arrange
        using var page = new PreviewPage(platform);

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
