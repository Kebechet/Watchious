using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;
using Xunit.Sdk;
using Xunit.v3;

// On a watch there is one app at a time.
[assembly: Parallelization(Mode = ParallelMode.None)]

namespace Watchious.EndToEnd.Tests;

// Where the tests run. Without the environment variable WATCHIOUS_TEST_WATCH, in this process. With "wearos", on the Wear OS watch or
// emulator that adb finds (ANDROID_SERIAL names one of several). With "watchos", in the watchOS simulator that runs, on a Mac. Both need
// a Debug build of samples/Watchious.Samples.Counter.App on the watch.
internal static class CounterWatch
{
    // The Assistant page's server, at the address in CounterApp.
    public const int AssistantPort = 5294;

    private const string ApplicationId = "com.kebechet.watchious.counter";

    public static async Task<WatchScreen> StartAsync(string? route = null)
    {
        var kind = Environment.GetEnvironmentVariable("WATCHIOUS_TEST_WATCH");
        var cancellationToken = TestContext.Current.CancellationToken;
        return kind switch
        {
            null or "" => await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = route }),
            "wearos" => await RemoteWatch.StartAsync(new WearOSApp(ApplicationId) { ComputerPorts = [AssistantPort] }, new RemoteWatchOptions { Route = route }, cancellationToken),
            "watchos" => await RemoteWatch.StartAsync(new WatchOSApp($"{ApplicationId}.watchkitapp"), new RemoteWatchOptions { Route = route }, cancellationToken),
            _ => throw new InvalidOperationException($"WATCHIOUS_TEST_WATCH is \"{kind}\", neither wearos nor watchos."),
        };
    }
}
