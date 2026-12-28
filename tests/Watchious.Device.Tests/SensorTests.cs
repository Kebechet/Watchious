using System.Collections.Concurrent;
using Watchious.Essentials;
using Watchious.Navigation;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class SensorTests(
    INavigation navigation,
    IAccelerometer accelerometer,
    IGyroscope gyroscope,
    IMagnetometer magnetometer,
    IBarometer barometer,
    IOrientationSensor orientation,
    IDeviceMotion deviceMotion,
    IAltimeter altimeter) : IDisposable
{
    private readonly IDisposable _motion = Watch.StartMotion();

    public void Dispose()
    {
        accelerometer.Stop();
        deviceMotion.Stop();
        altimeter.Stop();
        _motion.Dispose();
    }

    public async Task DisposedPageGetsNoMoreReadings()
    {
        // Arrange
        await navigation.GoToAsync(Routes.Sensor());
        await Eventually.IsTrueAsync(() => SensorPage.Readings > 0);

        // Act
        await navigation.GoBackAsync();
        await Eventually.IsTrueAsync(() => SensorPage.IsDisposed);
        // One may just be on its way to the page.
        await Task.Delay(200);
        var readingsOfPage = SensorPage.Readings;
        var readingsAfterwards = 0;
        void OnReadingChanged(object? sender, AccelerometerChangedEventArgs args) => Interlocked.Increment(ref readingsAfterwards);
        accelerometer.ReadingChanged += OnReadingChanged;
        try
        {
            accelerometer.Start(SensorSpeed.Game);
            await Eventually.IsTrueAsync(() => readingsAfterwards > 5);
        }
        finally
        {
            accelerometer.ReadingChanged -= OnReadingChanged;
        }

        // Assert
        Assert.Equal(readingsOfPage, SensorPage.Readings);
    }

    public async Task StopEndsTheReadings()
    {
        // Arrange
        var readings = 0;
        void OnReadingChanged(object? sender, AccelerometerChangedEventArgs args) => Interlocked.Increment(ref readings);
        accelerometer.ReadingChanged += OnReadingChanged;
        try
        {
            accelerometer.Start(SensorSpeed.Game);
            await Eventually.IsTrueAsync(() => readings > 0);

            // Act
            accelerometer.Stop();
            await Task.Delay(200);
            var readingsAtStop = readings;
            await Task.Delay(500);

            // Assert
            Assert.False(accelerometer.IsMonitoring);
            Assert.Equal(readingsAtStop, readings);
        }
        finally
        {
            accelerometer.ReadingChanged -= OnReadingChanged;
        }
    }

    public void StartingTwiceThrows()
    {
        // Act
        accelerometer.Start(SensorSpeed.Default);

        // Assert
        Assert.True(accelerometer.IsMonitoring);
        Assert.Throws<InvalidOperationException>(() => accelerometer.Start(SensorSpeed.Default));
    }

    public async Task HandlerThatThrowsDoesNotStopTheOthers()
    {
        // Arrange
        var readings = 0;
        void Throw(object? sender, AccelerometerChangedEventArgs args) => throw new InvalidOperationException("Thrown by a test.");
        void Count(object? sender, AccelerometerChangedEventArgs args) => Interlocked.Increment(ref readings);
        accelerometer.ReadingChanged += Throw;
        accelerometer.ReadingChanged += Count;
        try
        {
            // Act
            accelerometer.Start(SensorSpeed.Game);

            // Assert
            await Eventually.IsTrueAsync(() => readings > 2);
        }
        finally
        {
            accelerometer.ReadingChanged -= Throw;
            accelerometer.ReadingChanged -= Count;
        }
    }

    // A resting emulator's accelerometer reads gravity along one axis; the simulator's readings come from the tests.
    public async Task AccelerometerReadsInG()
    {
        // Arrange
        var reading = new TaskCompletionSource<AccelerometerData>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnReadingChanged(object? sender, AccelerometerChangedEventArgs args) => reading.TrySetResult(args.Reading);
        accelerometer.ReadingChanged += OnReadingChanged;
        try
        {
            // Act
            accelerometer.Start(SensorSpeed.Fastest);
            var data = await reading.Task.WaitAsync(TimeSpan.FromSeconds(20));

            // Assert
            Assert.InRange(data.Acceleration.Length(), 0.9f, 1.1f);
        }
        finally
        {
            accelerometer.ReadingChanged -= OnReadingChanged;
        }
    }

    public async Task DeviceMotionTakesTheAccelerationApart()
    {
        // Arrange
        var reading = new TaskCompletionSource<DeviceMotionData>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnReadingChanged(object? sender, DeviceMotionChangedEventArgs args) => reading.TrySetResult(args.Reading);
        deviceMotion.ReadingChanged += OnReadingChanged;
        try
        {
            // Act
            deviceMotion.Start(SensorSpeed.Game);
            var data = await reading.Task.WaitAsync(TimeSpan.FromSeconds(20));

            // Assert
            Assert.InRange(data.Gravity.Length(), 0.9f, 1.1f);
            Assert.InRange(data.UserAcceleration.Length(), 0, 0.2f);
        }
        finally
        {
            deviceMotion.ReadingChanged -= OnReadingChanged;
        }
    }

    public async Task AltimeterStartsAtZero()
    {
        // Arrange
        Assert.SkipUnless(OperatingSystem.IsAndroid() && altimeter.IsSupported, "Only Wear OS doesn't ask for this, and not every watch has the sensor.");
        var heights = new ConcurrentQueue<double>();
        void OnReadingChanged(object? sender, AltimeterChangedEventArgs args) => heights.Enqueue(args.Reading.RelativeAltitude);
        altimeter.ReadingChanged += OnReadingChanged;
        try
        {
            // Act
            await altimeter.StartAsync();
            await Eventually.IsTrueAsync(() => heights.Count > 2);

            // Assert
            var measured = heights.ToArray();
            Assert.Equal(0, measured[0]);
            Assert.True(measured.All(height => Math.Abs(height) < 5), string.Join(", ", measured));
            Assert.Throws<InvalidOperationException>(() => { _ = altimeter.StartAsync(); });
        }
        finally
        {
            altimeter.ReadingChanged -= OnReadingChanged;
        }
    }

    public void OnlyMissingSensorsThrow()
    {
        // Arrange
        (bool IsSupported, Action Start, Action Stop)[] sensors =
        [
            (gyroscope.IsSupported, () => gyroscope.Start(SensorSpeed.Default), gyroscope.Stop),
            (magnetometer.IsSupported, () => magnetometer.Start(SensorSpeed.Default), magnetometer.Stop),
            (barometer.IsSupported, () => barometer.Start(SensorSpeed.Default), barometer.Stop),
            (deviceMotion.IsSupported, () => deviceMotion.Start(SensorSpeed.Default), deviceMotion.Stop),
            (orientation.IsSupported, () => orientation.Start(SensorSpeed.Default), orientation.Stop),
        ];

        foreach (var (isSupported, start, stop) in sensors)
        {
            // Assert
            if (isSupported)
            {
                start();
                stop();
            }
            else
            {
                Assert.Throws<FeatureNotSupportedException>(start);
            }
        }
    }
}
