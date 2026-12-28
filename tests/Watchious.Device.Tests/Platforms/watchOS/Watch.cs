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

    public static bool CanAllowMicrophone => false;

    public static bool CanDenyNotifications => false;

    public static void AddTests(DeviceTestRunner runner)
    {
        runner
            .Add<FrameworkTests>()
            .Add<HttpClientFactoryTests>()
            .Add<WebAuthenticatorTests>()
            .Add<PrivateCloudComputeTests>()
            .Add<AppleStoreTests>()
            .Add<AppleSignInTests>();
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
        return new SimulatedMotion();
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

    [LibraryImport("__Internal", EntryPoint = "watchious_tests_simulate_motion")]
    private static partial void SimulateMotion(int isOn);

    [LibraryImport("__Internal", EntryPoint = "watchious_tests_report_motion")]
    private static partial void ReportMotion(double x, double y, double z);

    private sealed class SimulatedMotion : IDisposable
    {
        private readonly Timer _timer;

        public SimulatedMotion()
        {
            SimulateMotion(1);
            _timer = new Timer(_ => ReportMotion(0, 0, 1), null, TimeSpan.Zero, TimeSpan.FromMilliseconds(20));
        }

        public void Dispose()
        {
            _timer.Dispose();
            SimulateMotion(0);
        }
    }
}
