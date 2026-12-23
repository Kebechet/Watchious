using Microsoft.Extensions.DependencyInjection;
#if ANDROID
using Watchious.Hosts.WearOS;
#endif

namespace Watchious.Samples.HostEvents;

public static class HostEventsServiceCollectionExtensions
{
    public static IServiceCollection AddHostEvents(this IServiceCollection services)
    {
#if ANDROID
        services.AddSingleton<IWatchiousActivityExtension, HostEventsActivityExtension>();
#endif
        return services;
    }
}
