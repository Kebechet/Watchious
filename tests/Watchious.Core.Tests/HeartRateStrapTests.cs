using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Bluetooth;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class HeartRateStrapTests
{
    private static readonly Guid Measurement = BluetoothUuid.Create(0x2A37);

    private readonly FakeDevice _device = new();
    private readonly List<int> _rates = [];

    [Theory]
    [InlineData("00 48", 72, null, "")]
    [InlineData("01 48 01", 328, null, "")]
    [InlineData("04 48", 72, false, "")]
    [InlineData("06 48", 72, true, "")]
    // Touching without being able to tell.
    [InlineData("02 48", 72, null, "")]
    // Bytes that the flags don't name.
    [InlineData("00 48 00 04", 72, null, "")]
    [InlineData("10 3C 00 04 00 02", 60, null, "1000 500")]
    // The energy goes before the times between the beats.
    [InlineData("1E 3C FF FF 00 04", 60, true, "1000")]
    [InlineData("18 3C FF", 60, null, "")]
    [InlineData("10 3C 00 04 00", 60, null, "1000")]
    public void Measurement_IsRead(string value, int beatsPerMinute, bool? hasSkinContact, string intervals)
    {
        // Act
        var measurement = HeartRateMeasurement.Read(Convert.FromHexString(value.Replace(" ", "", StringComparison.Ordinal)));

        // Assert
        measurement.ShouldNotBeNull();
        (measurement.BeatsPerMinute, measurement.HasSkinContact).ShouldBe((beatsPerMinute, hasSkinContact));
        string.Join(' ', measurement.BeatIntervals.Select(interval => interval.TotalMilliseconds)).ShouldBe(intervals);
    }

    [Theory]
    [InlineData("")]
    [InlineData("00")]
    [InlineData("0148")]
    public void ValueThatIsTooShort_IsNoMeasurement(string value)
    {
        // Act & Assert
        HeartRateMeasurement.Read(Convert.FromHexString(value)).ShouldBeNull();
    }

    [Fact]
    public async Task Strap_TellsOnlyItsHeartRate()
    {
        // Arrange
        using var strap = new HeartRateStrap(_device);
        strap.HeartRateChanged += OnHeartRate;

        // Act
        await strap.StartAsync(TestContext.Current.CancellationToken);
        await strap.StartAsync(TestContext.Current.CancellationToken);
        _device.Tell(HeartRateStrap.Service, Measurement, 0, 72);
        _device.Tell(HeartRateStrap.Service, BluetoothUuid.Create(0x2A38), 0, 1);
        _device.Tell(BluetoothUuid.Create(0x180F), Measurement, 0, 2);
        _device.Tell(HeartRateStrap.Service, Measurement);

        // Assert
        _device.Subscribed.ShouldBe([(HeartRateStrap.Service, Measurement), (HeartRateStrap.Service, Measurement)]);
        _rates.ShouldBe([72]);
        strap.HeartRateChanged -= OnHeartRate;
    }

    [Fact]
    public async Task DisposedStrap_NoLongerListens()
    {
        // Arrange
        var strap = new HeartRateStrap(_device);
        strap.HeartRateChanged += OnHeartRate;
        await strap.StartAsync(TestContext.Current.CancellationToken);

        // Act
        strap.Dispose();
        _device.Tell(HeartRateStrap.Service, Measurement, 0, 72);

        // Assert
        _rates.ShouldBeEmpty();
        _device.HasSubscribers.ShouldBeFalse();
        _device.IsDisposed.ShouldBeFalse();
        strap.HeartRateChanged -= OnHeartRate;
    }

    [Fact]
    public async Task StrapThatRefuses_IsNotListenedTo()
    {
        // Arrange
        using var strap = new HeartRateStrap(_device);
        _device.Error = new IOException("No.");

        // Act & Assert
        await Should.ThrowAsync<IOException>(() => strap.StartAsync());
        _device.HasSubscribers.ShouldBeFalse();
    }

    [Theory]
    [InlineData(WatchPlatform.watchOS)]
    [InlineData(WatchPlatform.WearOS)]
    public async Task SamplesPage_ShowsTheMadeUpStrap(WatchPlatform platform)
    {
        // Arrange
        var device = new TestDevice { HeartRate = 131 };
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions
        {
            Platform = platform,
            Device = device,
            Route = "/strap",
        });

        // Act
        await watch.Find<Button>("Find a strap").TapAsync();
        var strap = await watch.WaitForAsync<Button>("Heart rate strap", cancellationToken: TestContext.Current.CancellationToken);
        await strap.TapAsync();

        // Assert
        await watch.WaitForAsync<Label>("131", cancellationToken: TestContext.Current.CancellationToken);
        await watch.WaitForAsync<Label>("458 ms between two beats", cancellationToken: TestContext.Current.CancellationToken);
        await watch.WaitForAsync<Label>("Battery 80%", cancellationToken: TestContext.Current.CancellationToken);

        // Act
        device.IsHeartRateStrapNear = false;
        await watch.WaitForAsync<Label>("-", cancellationToken: TestContext.Current.CancellationToken);
        device.IsHeartRateStrapNear = true;
        device.HeartRate = 99;

        // Assert
        await watch.WaitForAsync<Label>("99", cancellationToken: TestContext.Current.CancellationToken);
        await watch.Find<Button>("Stop").TapAsync();
        watch.Services.GetRequiredService<IBluetooth>().IsScanning.ShouldBeFalse();
        await watch.WaitForAsync<Button>("Find a strap", cancellationToken: TestContext.Current.CancellationToken);
    }

    private void OnHeartRate(object? sender, HeartRateMeasurement measurement)
    {
        _rates.Add(measurement.BeatsPerMinute);
    }

    private sealed class FakeDevice : IBluetoothDevice
    {
        public event EventHandler<BluetoothValue>? ValueChanged;

        public event EventHandler? Disconnected
        {
            add { }
            remove { }
        }

        public List<(Guid Service, Guid Characteristic)> Subscribed { get; } = [];

        public Exception? Error { get; set; }

        public bool HasSubscribers => ValueChanged is not null;

        public bool IsDisposed { get; private set; }

        public string Id => "strap";

        public string? Name => null;

        public bool IsConnected => true;

        public IReadOnlyList<BluetoothCharacteristic> Characteristics => [];

        public int LongestWriteWithoutResponse => 20;

        public void Tell(Guid service, Guid characteristic, params byte[] value)
        {
            ValueChanged?.Invoke(this, new BluetoothValue(service, characteristic, value));
        }

        public Task<byte[]> ReadAsync(Guid service, Guid characteristic, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task WriteAsync(Guid service, Guid characteristic, byte[] value, bool withResponse = true, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task SubscribeAsync(Guid service, Guid characteristic, CancellationToken cancellationToken = default)
        {
            Subscribed.Add((service, characteristic));
            return Error is null ? Task.CompletedTask : Task.FromException(Error);
        }

        public Task UnsubscribeAsync(Guid service, Guid characteristic, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public void Dispose()
        {
            IsDisposed = true;
        }
    }
}
