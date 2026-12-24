using System.Diagnostics;
using System.Runtime.CompilerServices;
using Xunit;

namespace Watchious.DeviceTests;

internal static class Eventually
{
    private static readonly TimeSpan DefaultTime = TimeSpan.FromSeconds(20);

    public static Task IsTrueAsync(Func<bool> condition, TimeSpan? time = null, [CallerArgumentExpression(nameof(condition))] string text = "")
    {
        return IsTrueAsync(() => Task.FromResult(condition()), time, text);
    }

    public static async Task IsTrueAsync(Func<Task<bool>> condition, TimeSpan? time = null, [CallerArgumentExpression(nameof(condition))] string text = "")
    {
        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            var isTrue = await condition();
            if (isTrue)
            {
                return;
            }

            if (Stopwatch.GetElapsedTime(started) > (time ?? DefaultTime))
            {
                Assert.Fail($"Not true after {(time ?? DefaultTime).TotalSeconds} seconds: {text}");
            }

            await Task.Delay(50);
        }
    }
}
