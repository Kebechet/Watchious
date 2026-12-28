using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class GoldenHostTests
{
    // A page can draw once more when a sensor's first reading comes, from another thread, while a test already looks at what is written down.
    [Fact]
    public async Task Text_IsWholeWhileThePageStillDraws()
    {
        // Arrange
        const int Batches = 3000;
        var golden = new GoldenHost("A page");
        var batch = new byte[400];

        // Act
        var draw = Task.Run(
            () =>
            {
                for (var number = 0; number < Batches; number++)
                {
                    golden.AddRefused("Again.", batch);
                }
            },
            TestContext.Current.CancellationToken);
        var texts = 0;
        while (!draw.IsCompleted)
        {
            golden.Text.ShouldStartWith("# A page\n");
            texts++;
        }

        await draw;

        // Assert
        texts.ShouldBeGreaterThan(0);
        golden.Text.Split("# Again.").Length.ShouldBe(Batches + 1);
    }
}
