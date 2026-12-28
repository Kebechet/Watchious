using Shouldly;
using Watchious.Bluetooth;
using Xunit;

namespace Watchious.Core.Tests;

// The made-up heart rate strap near the preview's watch.
public sealed class SimulatedBluetoothTests : IBluetoothListener
{
    private static readonly Guid Measurement = BluetoothUuid.Create(0x2A37);

    private readonly FakeSimulatedWatch _watch = new() { IsHeartRateStrapNear = true, HeartRate = 120 };
    private readonly SimulatedBluetooth _bluetooth;
    private readonly List<FoundBluetoothDevice> _found = [];
    private readonly List<BluetoothValue> _values = [];
    private int _disconnections;

    public SimulatedBluetoothTests()
    {
        _bluetooth = new SimulatedBluetooth(_watch);
    }

    void IBluetoothListener.OnValue(BluetoothValue value)
    {
        _values.Add(value);
    }

    void IBluetoothListener.OnDisconnected()
    {
        _disconnections++;
    }

    [Theory]
    [InlineData(null, true, 1)]
    [InlineData(0x180D, true, 1)]
    [InlineData(0x180D, false, 0)]
    // The battery's: a strap doesn't tell that service in its messages.
    [InlineData(0x180F, true, 0)]
    public void Search_FindsTheStrap(int? service, bool isNear, int expected)
    {
        // Arrange
        _watch.IsHeartRateStrapNear = isNear;

        // Act
        _bluetooth.StartScan(service is null ? [] : [BluetoothUuid.Create((ushort)service.Value)], _found.Add);
        _watch.Tick();

        // Assert
        _found.Count.ShouldBe(expected);
    }

    [Fact]
    public void SearchThatEnded_FindsNothing()
    {
        // Arrange
        _bluetooth.StartScan([], _found.Add);

        // Act
        _bluetooth.StopScan();
        _watch.Tick();

        // Assert
        _found.ShouldBeEmpty();
        _watch.IsTicking.ShouldBeFalse();
    }

    [Fact]
    public void OtherDevice_IsUnknown()
    {
        // Act
        var connecting = _bluetooth.ConnectAsync("other", this, TestContext.Current.CancellationToken);

        // Assert
        connecting.Exception?.InnerException.ShouldBeOfType<IOException>();
        connecting.IsFaulted.ShouldBeTrue();
    }

    [Fact]
    public async Task Connection_WaitsForTheStrap()
    {
        // Arrange
        _watch.IsHeartRateStrapNear = false;
        var connecting = ConnectAsync();

        // Act
        _watch.Tick();
        // It would go on on another thread.
        await Task.WhenAny(connecting, Task.Delay(100, TestContext.Current.CancellationToken));
        var isWaiting = !connecting.IsCompleted;
        _watch.IsHeartRateStrapNear = true;
        _watch.Tick();
        var link = await connecting;

        // Assert
        isWaiting.ShouldBeTrue();
        link.Name.ShouldBe("Heart rate strap");
    }

    [Fact]
    public async Task HeartRate_ComesWhileTheAppListens()
    {
        // Arrange
        var connecting = ConnectAsync();
        _watch.Tick();
        var link = await connecting;

        // Act
        _watch.Tick();
        await link.SetSubscribedAsync(HeartRateStrap.Service, Measurement, isSubscribed: true);
        _watch.Tick();
        await link.SetSubscribedAsync(HeartRateStrap.Service, Measurement, isSubscribed: false);
        _watch.Tick();

        // Assert
        HeartRateMeasurement.Read(_values.ShouldHaveSingleItem().Value)!.BeatsPerMinute.ShouldBe(120);
    }

    [Fact]
    public async Task StrapThatGoesAway_DisconnectsOnce()
    {
        // Arrange
        var connecting = ConnectAsync();
        _watch.Tick();
        await connecting;

        // Act
        _watch.IsHeartRateStrapNear = false;
        _watch.Tick();
        _watch.Tick();

        // Assert
        _disconnections.ShouldBe(1);
        _watch.IsTicking.ShouldBeFalse();
    }

    private Task<IBluetoothLink> ConnectAsync()
    {
        return _bluetooth.ConnectAsync("simulated-heart-rate-strap", this, TestContext.Current.CancellationToken);
    }
}
