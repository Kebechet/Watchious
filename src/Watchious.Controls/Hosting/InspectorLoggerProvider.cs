using Microsoft.Extensions.Logging;

namespace Watchious.Hosting;

// The app's log lines next to its patches and events in the inspector.
internal sealed class InspectorLoggerProvider(InspectorHost inspector) : PlatformLoggerProvider
{
    protected override void Write(LogLevel level, string category, string text)
    {
        inspector.ReportLog(level, category, text);
    }
}
