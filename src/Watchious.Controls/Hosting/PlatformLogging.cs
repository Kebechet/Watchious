using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Watchious.Hosting;

public static class PlatformLogging
{
    // What a host logs before the app says otherwise through builder.Logging: a Debug build from Debug, a Release build
    // from Information. Blazor's renderer writes several Debug lines for every render, so ASP.NET Core's categories start
    // at Warning, as in its own templates.
    public static ILoggingBuilder UseBuildDefaults(this ILoggingBuilder logging, bool isDebugBuild)
    {
        return logging
            .SetMinimumLevel(isDebugBuild ? LogLevel.Debug : LogLevel.Information)
            .AddFilter("Microsoft.AspNetCore", LogLevel.Warning)
            // Otherwise a line for every text that a page reads from its resx files, at each of its draws.
            .AddFilter("Microsoft.Extensions.Localization", LogLevel.Information);
    }
}
