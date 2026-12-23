using Microsoft.Extensions.Logging;
using Watchious.Hosting;
using Watchious.Hosts.watchOS.Essentials;

namespace Watchious.Hosts.watchOS;

// Apple's unified log, with the app's bundle identifier as the subsystem and the logger's category as the category:
// log stream --predicate 'subsystem == "<bundle identifier>"'. Through the SwiftUI host, whose own lines have the same
// subsystem.
internal sealed class UnifiedLogLoggerProvider : PlatformLoggerProvider
{
    // The unified log cuts a string off at 1 KB.
    protected override int MaxEntryBytes => 1000;

    protected override void Write(LogLevel level, string category, string text)
    {
        WatchOSNative.LogWrite((int)level, category, text);
    }
}
