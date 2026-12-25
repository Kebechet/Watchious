using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.Hosts.WearOS.Essentials;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

public class PowerTests
{
    [Fact]
    public void Battery_IsWatchedOnlyWhileAnEventHasAHandler()
    {
        // Arrange
        using var battery = new FakeBattery();

        // Act & Assert
        battery.Watched.ShouldBeEmpty();
        battery.BatteryInfoChanged += OnInfo;
        battery.BatteryInfoChanged += OnInfoToo;
        battery.Watched.ShouldBe(["info"]);
        battery.EnergySaverStatusChanged += OnSaver;
        battery.Watched.ShouldBe(["info", "saver"]);
        battery.BatteryInfoChanged -= OnInfo;
        battery.Watched.ShouldBe(["info", "saver"]);
        battery.BatteryInfoChanged -= OnInfoToo;
        battery.Watched.ShouldBe(["saver"]);
        battery.EnergySaverStatusChanged -= OnSaver;
        battery.Watched.ShouldBeEmpty();

        static void OnInfo(object? sender, BatteryInfoChangedEventArgs e)
        {
        }

        static void OnInfoToo(object? sender, BatteryInfoChangedEventArgs e)
        {
        }

        static void OnSaver(object? sender, EnergySaverStatusChangedEventArgs e)
        {
        }
    }

    // Android sends its battery broadcast once at the start, and again for each change of the temperature.
    [Fact]
    public void BatteryInfoChanged_ComesOnlyForAChange()
    {
        // Arrange
        using var battery = new FakeBattery();
        var changes = new List<(double?, BatteryState, BatteryPowerSource)>();
        battery.BatteryInfoChanged += OnChanged;

        // Act
        battery.Set(battery.CurrentInfo);
        battery.Set(new BatteryInfo(0.5, BatteryState.Charging, BatteryPowerSource.Wireless));
        battery.Set(new BatteryInfo(0.5, BatteryState.Charging, BatteryPowerSource.Wireless));
        battery.Set(new BatteryInfo(0.51, BatteryState.Charging, BatteryPowerSource.Wireless));
        battery.BatteryInfoChanged -= OnChanged;
        battery.Set(new BatteryInfo(1, BatteryState.Full, BatteryPowerSource.Wireless));

        // Assert
        changes.ShouldBe([(0.5, BatteryState.Charging, BatteryPowerSource.Wireless), (0.51, BatteryState.Charging, BatteryPowerSource.Wireless)]);

        void OnChanged(object? sender, BatteryInfoChangedEventArgs e)
        {
            sender.ShouldBe(battery);
            changes.Add((e.ChargeLevel, e.State, e.PowerSource));
        }
    }

    // What changed while nobody listened is no news to a handler that comes later.
    [Fact]
    public void BatteryInfoChanged_StartsFromTheStateOfThatMoment()
    {
        // Arrange
        using var battery = new FakeBattery();
        var count = 0;
        battery.BatteryInfoChanged += OnChanged;
        battery.BatteryInfoChanged -= OnChanged;
        battery.Set(new BatteryInfo(0.5, BatteryState.Charging, BatteryPowerSource.Wireless));

        // Act
        battery.BatteryInfoChanged += OnChanged;
        battery.Set(battery.CurrentInfo);

        // Assert
        count.ShouldBe(0);
        battery.BatteryInfoChanged -= OnChanged;

        void OnChanged(object? sender, BatteryInfoChangedEventArgs e)
        {
            count++;
        }
    }

    [Fact]
    public void Battery_Disposed_StopsWatching()
    {
        // Arrange
        var battery = new FakeBattery();
        var count = 0;
        battery.BatteryInfoChanged += (_, _) => count++;
        battery.EnergySaverStatusChanged += (_, _) => count++;

        // Act
        battery.Dispose();
        battery.Set(new BatteryInfo(0.5, BatteryState.Charging, BatteryPowerSource.Wireless));
        battery.SetSaver(EnergySaverStatus.On);

        // Assert
        battery.Watched.ShouldBeEmpty();
        count.ShouldBe(0);
    }

    [Fact]
    public void EnergySaverStatusChanged_SaysTheNewStatus()
    {
        // Arrange
        using var battery = new FakeBattery();
        var statuses = new List<EnergySaverStatus>();
        battery.EnergySaverStatusChanged += (_, e) => statuses.Add(e.EnergySaverStatus);

        // Act
        battery.SetSaver(EnergySaverStatus.On);
        battery.SetSaver(EnergySaverStatus.On);
        battery.SetSaver(EnergySaverStatus.Off);

        // Assert
        statuses.ShouldBe([EnergySaverStatus.On, EnergySaverStatus.Off]);
    }

    [Theory]
    [InlineData(2, 4, BatteryState.Charging, BatteryPowerSource.Wireless)]
    [InlineData(3, 0, BatteryState.Discharging, BatteryPowerSource.Battery)]
    [InlineData(4, 0, BatteryState.Discharging, BatteryPowerSource.Battery)]
    [InlineData(4, 4, BatteryState.NotCharging, BatteryPowerSource.Wireless)]
    [InlineData(5, 8, BatteryState.Full, BatteryPowerSource.AC)]
    [InlineData(5, 1, BatteryState.Full, BatteryPowerSource.AC)]
    [InlineData(2, 2, BatteryState.Charging, BatteryPowerSource.Usb)]
    [InlineData(1, -1, BatteryState.Unknown, BatteryPowerSource.Unknown)]
    [InlineData(-1, -1, BatteryState.Unknown, BatteryPowerSource.Unknown)]
    public void WearOS_BatteryNumbers(int status, int plugged, BatteryState state, BatteryPowerSource source)
    {
        // Act & Assert
        WearOSPower.ToState(status, plugged).ShouldBe(state);
        WearOSPower.ToPowerSource(plugged).ShouldBe(source);
    }

    [Theory]
    [InlineData(0, ThermalState.Nominal)]
    [InlineData(1, ThermalState.Fair)]
    [InlineData(2, ThermalState.Fair)]
    [InlineData(3, ThermalState.Serious)]
    [InlineData(4, ThermalState.Critical)]
    [InlineData(6, ThermalState.Critical)]
    public void WearOS_ThermalNumbers(int status, ThermalState state)
    {
        // Act & Assert
        WearOSPower.ToThermalState(status).ShouldBe(state);
    }

    [Fact]
    public async Task Preview_KnowsWhatEachWatchHas()
    {
        // Arrange
        await using var wearOS = CreatePreview(PreviewPlatform.WearOS);
        await using var watchOS = CreatePreview(PreviewPlatform.watchOS);

        // Act & Assert
        var wearDevice = wearOS.GetRequiredService<IDeviceInfo>();
        wearDevice.DeviceType.ShouldBe(DeviceType.Virtual);
        wearDevice.WristSide.ShouldBeNull();
        wearDevice.CrownSide.ShouldBeNull();
        var device = watchOS.GetRequiredService<IDeviceInfo>();
        device.WristSide.ShouldBe(WatchSide.Left);
        device.CrownSide.ShouldBe(WatchSide.Right);
        wearOS.GetRequiredService<IWaterLock>().IsSupported.ShouldBeFalse();
        Should.Throw<FeatureNotSupportedException>(() => wearOS.GetRequiredService<IWaterLock>().Enable());
        var waterLock = watchOS.GetRequiredService<IWaterLock>();
        waterLock.IsSupported.ShouldBeTrue();
        waterLock.Enable();
        var battery = watchOS.GetRequiredService<IBattery>();
        battery.PowerSource.ShouldBe(BatteryPowerSource.Battery);
        battery.EnergySaverStatus.ShouldBe(EnergySaverStatus.Off);
        watchOS.GetRequiredService<IThermalStatus>().State.ShouldBe(ThermalState.Nominal);
        Should.Throw<FeatureNotSupportedException>(() => watchOS.GetRequiredService<IOffBodySensor>().Start());
    }

    private static ServiceProvider CreatePreview(PreviewPlatform platform)
    {
        var services = new ServiceCollection();
        services.AddSingleton(TestWatchEvents.Unguarded);
        PreviewEssentials.AddTo(services, new PreviewWatch(platform));
        services.AddLogging(logging => logging.ClearProviders());
        return services.BuildServiceProvider();
    }

    private sealed class FakeBattery() : Battery(TestWatchEvents.Unguarded)
    {
        private EnergySaverStatus _energySaverStatus = EnergySaverStatus.Off;

        public List<string> Watched { get; } = [];

        public BatteryInfo CurrentInfo { get; private set; } = new(0.8, BatteryState.Discharging, BatteryPowerSource.Battery);

        public override EnergySaverStatus EnergySaverStatus => _energySaverStatus;

        protected override BatteryInfo Info => CurrentInfo;

        public void Set(BatteryInfo info)
        {
            CurrentInfo = info;
            CheckInfo();
        }

        public void SetSaver(EnergySaverStatus status)
        {
            _energySaverStatus = status;
            CheckEnergySaverStatus();
        }

        protected override void StartInfo()
        {
            Watched.Add("info");
        }

        protected override void StopInfo()
        {
            Watched.Remove("info");
        }

        protected override void StartEnergySaverStatus()
        {
            Watched.Add("saver");
        }

        protected override void StopEnergySaverStatus()
        {
            Watched.Remove("saver");
        }
    }
}
