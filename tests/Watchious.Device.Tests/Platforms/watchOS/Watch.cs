using System.Runtime.InteropServices;
using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

// What the tests need from the watch beyond Watchious's own services (Tests.swift).
internal static partial class Watch
{
    // run-device-tests.py's file, on the Mac.
    private static readonly string? ResultsFile = Environment.GetEnvironmentVariable("WATCHIOUS_TEST_RESULTS");

    public static bool CanAllowHealth => false;

    public static bool CanDenyNotifications => false;

    public static void AddTests(DeviceTestRunner runner)
    {
        runner
            .Add<FrameworkTests>()
            .Add<HttpClientFactoryTests>();
    }

    public static void Write(string line)
    {
        Console.WriteLine(line);
        if (ResultsFile is not null)
        {
            File.AppendAllText(ResultsFile, line + "\n");
        }
    }

    // The simulator has no motion sensors.
    public static IDisposable StartMotion()
    {
        return new SimulatedAccelerometer();
    }

    public static Task AllowNotificationsAsync()
    {
        AllowNotifications();
        return Task.CompletedTask;
    }

    public static Task<IReadOnlyList<string>> GetShownNotificationsAsync()
    {
        return Task.Run<IReadOnlyList<string>>(() => GetShownNotifications().Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    // An app can't leave the screen on its own, so the host is told that it did.
    public static Task LeaveAppAsync()
    {
        SetAppState((int)AppState.Background);
        return Task.CompletedTask;
    }

    public static Task ReturnToAppAsync()
    {
        SetAppState((int)AppState.Active);
        return Task.CompletedTask;
    }

    public static void DimScreen()
    {
        SetDimmed(1);
    }

    public static void WakeScreen()
    {
        SetDimmed(0);
    }

    public static void LoseSecureStorageKey()
    {
        Assert.Skip("The Keychain keeps no key of the app's.");
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_tests_allow_notifications")]
    private static partial void AllowNotifications();

    [LibraryImport("__Internal", EntryPoint = "watchious_tests_shown_notifications", StringMarshalling = StringMarshalling.Utf8)]
    private static partial string GetShownNotifications();

    [LibraryImport("__Internal", EntryPoint = "watchious_tests_set_app_state")]
    private static partial void SetAppState(int state);

    [LibraryImport("__Internal", EntryPoint = "watchious_tests_set_dimmed")]
    private static partial void SetDimmed(int isDimmed);

    [LibraryImport("__Internal", EntryPoint = "watchious_tests_simulate_accelerometer")]
    private static partial void SimulateAccelerometer(int isOn);

    [LibraryImport("__Internal", EntryPoint = "watchious_tests_report_accelerometer")]
    private static partial void ReportAccelerometer(double x, double y, double z);

    private sealed class SimulatedAccelerometer : IDisposable
    {
        private readonly Timer _timer;

        public SimulatedAccelerometer()
        {
            SimulateAccelerometer(1);
            _timer = new Timer(_ => ReportAccelerometer(0, 0, 1), null, TimeSpan.Zero, TimeSpan.FromMilliseconds(20));
        }

        public void Dispose()
        {
            _timer.Dispose();
            SimulateAccelerometer(0);
        }
    }
}
