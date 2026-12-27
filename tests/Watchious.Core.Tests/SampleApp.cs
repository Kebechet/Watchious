using Microsoft.Extensions.DependencyInjection;
using Watchious.Hosting;
using Watchious.Preview;
using Watchious.Samples.Counter;

namespace Watchious.Core.Tests;

internal static class SampleApp
{
    // The counter sample with the preview's stand-ins for the watch APIs, which its hosted service needs from the start. Its Weather page
    // asks for the weather as soon as it opens.
    public static WatchiousApp Create()
    {
        using (WatchiousPlatform.ConfigureServices(
            services => PreviewEssentials.AddTo(services, new PreviewWatch(PreviewPlatform.WearOS)),
            services => services.AddSingleton(new HttpClient(new WeatherNetwork()))))
        {
            return CounterApp.CreateWatchiousApp();
        }
    }
}
