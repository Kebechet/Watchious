using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Watchious.Hosting;

/// <summary>For the hosts: what an app logs before it says otherwise.</summary>
public static class PlatformLogging
{
    /// <summary>
    /// What a host logs before the app says otherwise through builder.Logging: a Debug build from Debug, a Release build from
    /// Information.
    /// </summary>
    /// <remarks>
    /// Blazor's renderer writes several Debug lines for every render, so ASP.NET Core's categories start at Warning, as in its
    /// own templates.
    /// </remarks>
    /// <param name="logging">The app's logging.</param>
    /// <param name="isDebugBuild">Whether it is a Debug build.</param>
    /// <returns>The same logging.</returns>
    public static ILoggingBuilder UseBuildDefaults(this ILoggingBuilder logging, bool isDebugBuild)
    {
        return logging
            .SetMinimumLevel(isDebugBuild ? LogLevel.Debug : LogLevel.Information)
            .AddFilter("Microsoft.AspNetCore", LogLevel.Warning)
            // Otherwise a line for every text that a page reads from its resx files, at each of its draws.
            .AddFilter("Microsoft.Extensions.Localization", LogLevel.Information);
    }
}
