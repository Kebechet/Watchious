using Java.Util;

namespace Watchious.Bluetooth.WearOS;

internal static class AndroidUuids
{
    public static UUID From(Guid id)
    {
        return UUID.FromString(id.ToString())!;
    }

    public static Guid Read(UUID id)
    {
        return Guid.Parse(id.ToString());
    }
}
