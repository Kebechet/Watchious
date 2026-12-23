using Android.Util;
using Microsoft.Extensions.Logging;
using Watchious.Hosting;

namespace Watchious.Hosts.WearOS;

// adb logcat -s Watchious shows these lines and the Compose host's own, which has the same tag.
internal sealed class LogcatLoggerProvider : PlatformLoggerProvider
{
    private const string Tag = "Watchious";

    // logcat keeps about 4 KB of an entry, the tag and the category included.
    protected override int MaxEntryBytes => 3500;

    protected override void Write(LogLevel level, string category, string text)
    {
        Log.WriteLine(ToPriority(level), Tag, $"{category}: {text}");
    }

    private static LogPriority ToPriority(LogLevel level)
    {
        return level switch
        {
            LogLevel.Trace => LogPriority.Verbose,
            LogLevel.Debug => LogPriority.Debug,
            LogLevel.Information => LogPriority.Info,
            LogLevel.Warning => LogPriority.Warn,
            _ => LogPriority.Error,
        };
    }
}
