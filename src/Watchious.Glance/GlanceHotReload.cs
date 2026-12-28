using System.Reflection.Metadata;
using Watchious.Glance;

[assembly: MetadataUpdateHandler(typeof(GlanceHotReload))]

namespace Watchious.Glance;

// Hears from .NET that Hot Reload (dotnet watch, or an IDE) changed the running app's code.
internal static class GlanceHotReload
{
    public static event Action? CodeChanged;

    internal static void UpdateApplication(Type[]? updatedTypes)
    {
        CodeChanged?.Invoke();
    }
}
