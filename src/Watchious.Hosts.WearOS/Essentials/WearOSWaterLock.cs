using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

internal sealed class WearOSWaterLock : IWaterLock
{
    public bool IsSupported => false;

    public bool IsEnabled => false;

    public void Enable()
    {
        throw new FeatureNotSupportedException("Wear OS lets no app turn its touch lock on.");
    }
}
