using System.Collections.Concurrent;
using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class LifecycleTests(IAppLifecycle lifecycle, IAmbientMode ambientMode)
{
    public async Task AppThatLeavesTheScreenIsInTheBackground()
    {
        // Arrange
        await ShowAppAsync();
        var states = new ConcurrentQueue<AppState>();
        void OnStateChanged(object? sender, AppStateChangedEventArgs args) => states.Enqueue(args.State);
        lifecycle.StateChanged += OnStateChanged;
        try
        {
            // Act
            await Watch.LeaveAppAsync();
            await Eventually.IsTrueAsync(() => lifecycle.State == AppState.Background);
            await Watch.ReturnToAppAsync();
            await Eventually.IsTrueAsync(() => lifecycle.State == AppState.Active);
        }
        finally
        {
            lifecycle.StateChanged -= OnStateChanged;
        }

        // Assert
        Assert.Contains(AppState.Background, states);
        await Eventually.IsTrueAsync(() => states.Last() == AppState.Active);
    }

    public async Task RemovedHandlerHearsNothingMore()
    {
        // Arrange
        await ShowAppAsync();
        var changes = 0;
        var changesOfOther = 0;
        void Removed(object? sender, AppStateChangedEventArgs args) => Interlocked.Increment(ref changes);
        void Kept(object? sender, AppStateChangedEventArgs args) => Interlocked.Increment(ref changesOfOther);
        lifecycle.StateChanged += Removed;
        lifecycle.StateChanged += Kept;
        try
        {
            // Act
            lifecycle.StateChanged -= Removed;
            await Watch.LeaveAppAsync();
            await Eventually.IsTrueAsync(() => lifecycle.State == AppState.Background);
            await Watch.ReturnToAppAsync();
            await Eventually.IsTrueAsync(() => lifecycle.State == AppState.Active);

            // Assert
            await Eventually.IsTrueAsync(() => changesOfOther >= 2);
            Assert.Equal(0, changes);
        }
        finally
        {
            lifecycle.StateChanged -= Kept;
        }
    }

    public async Task DimmedScreenIsAmbient()
    {
        // Arrange
        await ShowAppAsync();
        var changes = new ConcurrentQueue<bool>();
        void OnAmbientModeChanged(object? sender, AmbientModeChangedEventArgs args) => changes.Enqueue(args.IsAmbient);
        ambientMode.AmbientModeChanged += OnAmbientModeChanged;
        try
        {
            Assert.False(ambientMode.IsAmbient);

            // Act
            Watch.DimScreen();
            await Eventually.IsTrueAsync(() => ambientMode.IsAmbient);
            Watch.WakeScreen();
            await Eventually.IsTrueAsync(() => !ambientMode.IsAmbient);
        }
        finally
        {
            Watch.WakeScreen();
            ambientMode.AmbientModeChanged -= OnAmbientModeChanged;
        }

        // Assert
        Assert.Equal([true, false], changes);
    }

    // In the simulator an app that nobody taps may count as inactive.
    private async Task ShowAppAsync()
    {
        await Watch.ReturnToAppAsync();
        await Eventually.IsTrueAsync(() => lifecycle.State == AppState.Active);
    }
}
