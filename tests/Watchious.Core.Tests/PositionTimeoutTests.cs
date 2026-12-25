using Shouldly;
using Watchious.Hosts.WearOS.Essentials;
using Xunit;

namespace Watchious.Core.Tests;

public class PositionTimeoutTests
{
    private readonly ManualClock _clock = new();
    private int _count;

    [Fact]
    public void PositionsStop_IsToldOnce_AndAgainAfterTheNextPosition()
    {
        // Arrange
        using var timeout = Create();

        // Act & Assert
        _clock.Advance(TimeSpan.FromSeconds(50));
        timeout.Restart();
        _clock.Advance(TimeSpan.FromSeconds(50));
        _count.ShouldBe(0);
        _clock.Advance(TimeSpan.FromSeconds(10));
        _count.ShouldBe(1);
        _clock.Advance(TimeSpan.FromMinutes(10));
        _count.ShouldBe(1);
        timeout.Restart();
        _clock.Advance(TimeSpan.FromMinutes(1));
        _count.ShouldBe(2);
    }

    [Theory]
    [InlineData(1, 0, 60)]
    [InlineData(30, 0, 90)]
    [InlineData(1, 300, 360)]
    public void Time_LeavesRoomForRareAndGroupedPositions(int minimumTime, int maximumDelay, int time)
    {
        // Arrange
        using var timeout = Create(minimumTime, maximumDelay);

        // Act & Assert
        _clock.Advance(TimeSpan.FromSeconds(time - 1));
        _count.ShouldBe(0);
        _clock.Advance(TimeSpan.FromSeconds(1));
        _count.ShouldBe(1);
    }

    [Fact]
    public void AfterTheAppWasFrozen_ThePositionsGetTheirTimeAgain()
    {
        // Arrange
        using var timeout = Create();

        // Act & Assert
        _clock.Advance(TimeSpan.FromMinutes(20));
        _count.ShouldBe(0);
        _clock.Advance(TimeSpan.FromMinutes(1));
        _count.ShouldBe(1);
    }

    [Fact]
    public void Stopped_IsSilentUntilRestarted()
    {
        // Arrange
        using var timeout = Create();

        // Act & Assert
        timeout.Stop();
        _clock.Advance(TimeSpan.FromMinutes(1));
        _count.ShouldBe(0);
        timeout.Restart();
        _clock.Advance(TimeSpan.FromMinutes(1));
        _count.ShouldBe(1);
    }

    private PositionTimeout Create(int minimumTime = 1, int maximumDelay = 0)
    {
        return new PositionTimeout(TimeSpan.FromSeconds(minimumTime), TimeSpan.FromSeconds(maximumDelay), _clock, () => _count++);
    }
}
