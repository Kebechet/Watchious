using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Watchious.Essentials;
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
            services => PreviewEssentials.AddTo(services, new PreviewWatch(PreviewPlatform.WearOS) { Storage = new PreviewStorage() }),
            services => services.AddSingleton(new HttpClient(new WeatherNetwork()))))
        {
            return CounterApp.CreateWatchiousApp();
        }
    }

    // The counter sample for a preview or a live host. They keep what an app saves until its next run, which here is another test's.
    public static WatchiousApp CreateOnNewWatch()
    {
        var platform = new ServiceCollection();
        WatchiousPlatform.AddServices(platform);
        using (WatchiousPlatform.ConfigureServices(
            services => services.Add(platform),
            services => services.AddSingleton<IPreferences>(new MemoryPreferences())))
        {
            return CounterApp.CreateWatchiousApp();
        }
    }
}
