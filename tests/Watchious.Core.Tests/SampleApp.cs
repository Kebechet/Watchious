using Watchious.Hosting;
using Watchious.Preview;
using Watchious.Samples.Counter;

namespace Watchious.Core.Tests;

internal static class SampleApp
{
    // The counter sample with the preview's stand-ins for the watch APIs, which its hosted service needs from the start.
    public static WatchiousApp Create()
    {
        using (WatchiousPlatform.ConfigureServices(services => PreviewEssentials.AddTo(services, new PreviewWatch(PreviewPlatform.WearOS))))
        {
            return CounterApp.CreateWatchiousApp();
        }
    }
}
